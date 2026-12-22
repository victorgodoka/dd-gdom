using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Godot;

namespace Gdom.Linux;

/// <summary>
/// A WebKitGTK view in a borderless GTK window that is reparented into the Godot window. X11 only.
/// </summary>
/// <remarks>
/// Needs GTK 3 and WebKitGTK 4.1 (<c>libwebkit2gtk-4.1</c>) at run time. Godot does not run a GLib main loop,
/// so pending GTK events are handled once per frame. GTK draws in its own X11 window, which cannot blend with
/// the game: a transparent background is not available here.
/// </remarks>
[SupportedOSPlatform("linux")]
internal sealed unsafe partial class LinuxWebViewBackend : IWebViewBackend
{
    /// <summary>
    /// The URL scheme served from Godot's file system.
    /// </summary>
    private const string Scheme = "app";

    /// <summary>
    /// The GTK 3 library.
    /// </summary>
    private const string Gtk = "libgtk-3.so.0";

    /// <summary>
    /// The GDK 3 library.
    /// </summary>
    private const string Gdk = "libgdk-3.so.0";

    /// <summary>
    /// The GObject library.
    /// </summary>
    private const string GObject = "libgobject-2.0.so.0";

    /// <summary>
    /// The GLib library.
    /// </summary>
    private const string GLib = "libglib-2.0.so.0";

    /// <summary>
    /// The GIO library.
    /// </summary>
    private const string Gio = "libgio-2.0.so.0";

    /// <summary>
    /// The WebKitGTK 4.1 library.
    /// </summary>
    private const string WebKit = "libwebkit2gtk-4.1.so.0";

    /// <summary>
    /// The JavaScriptCore library that ships with WebKitGTK.
    /// </summary>
    private const string JavaScriptCore = "libjavascriptcoregtk-4.1.so.0";

    /// <summary>
    /// The Xlib library.
    /// </summary>
    private const string X11 = "libX11.so.6";

    /// <summary>
    /// <c>GTK_WINDOW_POPUP</c>: a window without decorations.
    /// </summary>
    private const int GtkWindowPopup = 1;

    /// <summary>
    /// <c>WEBKIT_USER_CONTENT_INJECT_TOP_FRAME</c>: the script runs in the main frame only.
    /// </summary>
    private const int InjectTopFrame = 1;

    /// <summary>
    /// <c>WEBKIT_USER_SCRIPT_INJECT_AT_DOCUMENT_START</c>: the script runs before the page's own scripts.
    /// </summary>
    private const int InjectAtDocumentStart = 0;

    /// <summary>
    /// <c>WEBKIT_LOAD_STARTED</c>.
    /// </summary>
    private const int LoadStarted = 0;

    /// <summary>
    /// <c>WEBKIT_LOAD_COMMITTED</c>.
    /// </summary>
    private const int LoadCommitted = 2;

    /// <summary>
    /// <c>WEBKIT_POLICY_DECISION_TYPE_NEW_WINDOW_ACTION</c>.
    /// </summary>
    private const int DecisionNewWindow = 1;

    /// <summary>
    /// <c>RevertToParent</c> of Xlib: where the focus goes when the focused window disappears.
    /// </summary>
    private const int RevertToParent = 2;

    /// <summary>
    /// Backends by view. The <c>app://</c> handler is registered once for every view, so it finds its backend here.
    /// </summary>
    private static readonly Dictionary<IntPtr, LinuxWebViewBackend> Views = new();

    /// <summary>
    /// Whether GTK was initialized and the <c>app://</c> scheme registered. Done once for the process.
    /// </summary>
    private static bool _initialized;

    /// <summary>
    /// The window handle, bridge script and content resolver.
    /// </summary>
    private readonly WebViewBackendOptions _options;

    /// <summary>
    /// Keeps this object alive and reachable from the native callbacks.
    /// </summary>
    private GCHandle _self;

    /// <summary>
    /// The GTK popup window that holds the view.
    /// </summary>
    private IntPtr _window;

    /// <summary>
    /// The WebKit web view.
    /// </summary>
    private IntPtr _view;

    /// <summary>
    /// The GDK display of the window.
    /// </summary>
    private IntPtr _display;

    /// <summary>
    /// The X11 display behind <see cref="_display"/>.
    /// </summary>
    private IntPtr _xDisplay;

    /// <summary>
    /// The X11 id of the GTK window, reparented into the game's window.
    /// </summary>
    private nuint _xWindow;

    /// <inheritdoc/>
    public event Action<string>? MessageReceived;

    /// <inheritdoc/>
    public event Action<string>? ConsoleReceived;

    /// <inheritdoc/>
    public event Action? PageReady;

    /// <inheritdoc/>
    public event Action? NavigationStarted;

    /// <inheritdoc/>
    public event Action? NavigationCommitted;

    /// <inheritdoc/>
    public event Action? NavigationFailed;

    /// <inheritdoc/>
    public event Action? ContentProcessTerminated;

    /// <summary>
    /// Creates the web view, hidden, inside the given window.
    /// </summary>
    /// <remarks>
    /// The view lives in a GTK popup window: it has no frame and the window manager leaves it alone, so it can
    /// live inside Godot's window.
    /// </remarks>
    /// <param name="options">The window handle, bridge script and content resolver.</param>
    /// <exception cref="InvalidOperationException">GTK could not start, or the window handle is not an X11 window.</exception>
    /// <exception cref="DllNotFoundException">GTK 3 or WebKitGTK 4.1 is not installed.</exception>
    public LinuxWebViewBackend(WebViewBackendOptions options)
    {
        _options = options;
        EnsureInitialized();
        if (options.TransparentBackground)
            GD.PushWarning("GdomUi: a transparent background is not available on Linux.");

        _self = GCHandle.Alloc(this);
        var self = GCHandle.ToIntPtr(_self);

        var manager = webkit_user_content_manager_new();
        Connect(manager, "script-message-received::godot", (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&OnMessage, self);
        Connect(manager, "script-message-received::godotConsole", (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&OnConsole, self);
        Connect(manager, "script-message-received::godotReady", (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&OnReady, self);
        foreach (var channel in (string[])["godot", "godotConsole", "godotReady"])
            webkit_user_content_manager_register_script_message_handler(manager, channel);
        var script = webkit_user_script_new(options.BridgeScript, InjectTopFrame, InjectAtDocumentStart, IntPtr.Zero, IntPtr.Zero);
        webkit_user_content_manager_add_script(manager, script);
        webkit_user_script_unref(script);

        _view = webkit_web_view_new_with_user_content_manager(manager);
        g_object_unref(manager);
        Views[_view] = this;
        webkit_settings_set_enable_developer_extras(webkit_web_view_get_settings(_view), options.DeveloperTools ? 1 : 0);
        Connect(_view, "load-changed", (IntPtr)(delegate* unmanaged<IntPtr, int, IntPtr, void>)&OnLoadChanged, self);
        Connect(_view, "load-failed", (IntPtr)(delegate* unmanaged<IntPtr, int, IntPtr, IntPtr, IntPtr, int>)&OnLoadFailed, self);
        Connect(_view, "decide-policy", (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, int, IntPtr, int>)&OnDecidePolicy, self);
        Connect(_view, "web-process-terminated", (IntPtr)(delegate* unmanaged<IntPtr, int, IntPtr, void>)&OnProcessTerminated, self);

        _window = gtk_window_new(GtkWindowPopup);
        gtk_container_add(_window, _view);
        gtk_widget_show(_view);
        gtk_widget_realize(_window);
        var gdkWindow = gtk_widget_get_window(_window);
        _display = gdk_window_get_display(gdkWindow);
        _xDisplay = gdk_x11_display_get_xdisplay(_display);
        _xWindow = gdk_x11_window_get_xid(gdkWindow);

        gdk_x11_display_error_trap_push(_display);
        XReparentWindow(_xDisplay, _xWindow, (nuint)options.WindowHandle, 0, 0);
        gdk_display_sync(_display);
        if (gdk_x11_display_error_trap_pop(_display) != 0)
        {
            Dispose();
            throw new InvalidOperationException("The Godot window is not a usable X11 window.");
        }
    }

    /// <inheritdoc/>
    public string CurrentUrl => _view == IntPtr.Zero ? string.Empty : Marshal.PtrToStringUTF8(webkit_web_view_get_uri(_view)) ?? string.Empty;

    /// <inheritdoc/>
    public void Load(string url) => webkit_web_view_load_uri(_view, url);

    /// <inheritdoc/>
    public void Reload() => webkit_web_view_reload(_view);

    /// <inheritdoc/>
    public void EvaluateJavaScript(string script) => webkit_web_view_run_javascript(_view, script, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

    /// <inheritdoc/>
    public void SetVisible(bool visible)
    {
        if (visible)
        {
            gtk_widget_show(_window);
            gtk_widget_grab_focus(_view);
            Focus(_xWindow);
        }
        else
        {
            gtk_widget_hide(_window);
            Focus((nuint)_options.WindowHandle);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Godot counts pixels; GTK counts units of its scale factor, so the size is divided by it.
    /// </remarks>
    public void Resize(int width, int height)
    {
        var scale = Math.Max(1, gtk_widget_get_scale_factor(_window));
        gtk_window_resize(_window, Math.Max(1, width / scale), Math.Max(1, height / scale));
    }

    /// <summary>
    /// Destroys the GTK window and the web view in it.
    /// </summary>
    public void Dispose()
    {
        if (_window == IntPtr.Zero)
            return;
        Views.Remove(_view);
        gtk_widget_destroy(_window);
        _window = _view = IntPtr.Zero;
        _self.Free();
    }

    /// <summary>
    /// Starts GTK on X11, registers the <c>app://</c> scheme and begins handling GTK events every frame, once.
    /// </summary>
    /// <remarks>
    /// GTK is told not to set the locale: it would otherwise switch the process to the user's locale, which
    /// changes how Godot parses numbers.
    /// </remarks>
    /// <exception cref="InvalidOperationException">GTK could not open the display.</exception>
    private static void EnsureInitialized()
    {
        if (_initialized)
            return;

        gdk_set_allowed_backends("x11");
        gtk_disable_setlocale();
        if (gtk_init_check(IntPtr.Zero, IntPtr.Zero) == 0)
            throw new InvalidOperationException("GTK could not open the X11 display.");

        var context = webkit_web_context_get_default();
        webkit_web_context_register_uri_scheme(context, Scheme, (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, void>)&OnSchemeRequest, IntPtr.Zero, IntPtr.Zero);
        var security = webkit_web_context_get_security_manager(context);
        webkit_security_manager_register_uri_scheme_as_secure(security, Scheme);
        webkit_security_manager_register_uri_scheme_as_cors_enabled(security, Scheme);

        ((SceneTree)Engine.GetMainLoop()).ProcessFrame += Pump;
        _initialized = true;
    }

    /// <summary>
    /// Handles the GTK events that are waiting, without blocking the frame.
    /// </summary>
    /// <remarks>
    /// At most 64 events are handled a frame. Raise the limit if the page ever falls behind the game.
    /// </remarks>
    private static void Pump()
    {
        for (var handled = 0; handled < 64 && g_main_context_iteration(IntPtr.Zero, 0) != 0; handled++)
        {
        }
    }

    /// <summary>
    /// Gives keyboard focus to an X11 window, ignoring the error X raises when it is not on screen yet.
    /// </summary>
    /// <param name="window">The window.</param>
    private void Focus(nuint window)
    {
        gdk_display_sync(_display);
        gdk_x11_display_error_trap_push(_display);
        XSetInputFocus(_xDisplay, window, RevertToParent, 0);
        gdk_x11_display_error_trap_pop_ignored(_display);
    }

    /// <summary>
    /// Connects a GObject signal to a static callback.
    /// </summary>
    /// <param name="instance">The object that emits the signal.</param>
    /// <param name="signal">The signal name.</param>
    /// <param name="callback">The unmanaged callback.</param>
    /// <param name="data">Passed to the callback as its last argument.</param>
    private static void Connect(IntPtr instance, string signal, IntPtr callback, IntPtr data) =>
        g_signal_connect_data(instance, signal, callback, data, IntPtr.Zero, 0);

    /// <summary>
    /// Runs a callback body for the backend behind a signal's user data; exceptions must not reach native code.
    /// </summary>
    /// <param name="data">The user data of the signal.</param>
    /// <param name="what">What was being handled, for the error message.</param>
    /// <param name="action">The body.</param>
    private static void Guard(IntPtr data, string what, Action<LinuxWebViewBackend> action)
    {
        try
        {
            if (GCHandle.FromIntPtr(data).Target is LinuxWebViewBackend backend)
                action(backend);
        }
        catch (Exception exception)
        {
            GD.PushError($"GdomUi: failed to handle {what}: {exception}");
        }
    }

    /// <summary>
    /// Reads the string a page passed to <c>postMessage</c>.
    /// </summary>
    /// <param name="result">The <c>WebKitJavascriptResult</c> of the message.</param>
    /// <returns>The text.</returns>
    private static string MessageText(IntPtr result)
    {
        var text = jsc_value_to_string(webkit_javascript_result_get_js_value(result));
        try
        {
            return Marshal.PtrToStringUTF8(text) ?? string.Empty;
        }
        finally
        {
            g_free(text);
        }
    }

    /// <summary>
    /// Called by WebKit for each message on the <c>godot</c> channel.
    /// </summary>
    [UnmanagedCallersOnly]
    private static void OnMessage(IntPtr manager, IntPtr result, IntPtr data) =>
        Guard(data, "a page message", backend => backend.MessageReceived?.Invoke(MessageText(result)));

    /// <summary>
    /// Called by WebKit for each message on the <c>godotConsole</c> channel.
    /// </summary>
    [UnmanagedCallersOnly]
    private static void OnConsole(IntPtr manager, IntPtr result, IntPtr data) =>
        Guard(data, "a console entry", backend => backend.ConsoleReceived?.Invoke(MessageText(result)));

    /// <summary>
    /// Called by WebKit for each message on the <c>godotReady</c> channel.
    /// </summary>
    [UnmanagedCallersOnly]
    private static void OnReady(IntPtr manager, IntPtr result, IntPtr data) =>
        Guard(data, "a ready signal", backend => backend.PageReady?.Invoke());

    /// <summary>
    /// Called by WebKit when a navigation starts, commits or finishes.
    /// </summary>
    [UnmanagedCallersOnly]
    private static void OnLoadChanged(IntPtr view, int loadEvent, IntPtr data) =>
        Guard(data, "a navigation", backend =>
        {
            if (loadEvent == LoadStarted)
                backend.NavigationStarted?.Invoke();
            else if (loadEvent == LoadCommitted)
                backend.NavigationCommitted?.Invoke();
        });

    /// <summary>
    /// Called by WebKit when a navigation fails. Returns 0 so WebKit shows its own error page.
    /// </summary>
    [UnmanagedCallersOnly]
    private static int OnLoadFailed(IntPtr view, int loadEvent, IntPtr uri, IntPtr error, IntPtr data)
    {
        Guard(data, "a failed navigation", backend => backend.NavigationFailed?.Invoke());
        return 0;
    }

    /// <summary>
    /// Called by WebKit when the process that renders the page ends unexpectedly.
    /// </summary>
    [UnmanagedCallersOnly]
    private static void OnProcessTerminated(IntPtr view, int reason, IntPtr data) =>
        Guard(data, "a crashed page", backend => backend.ContentProcessTerminated?.Invoke());

    /// <summary>
    /// Keeps the view on <c>app://</c> and sends web links to the system browser.
    /// </summary>
    /// <remarks>
    /// Frames are held to <c>app://</c> too, because this API does not tell them apart from the main frame.
    /// Allow them here if a page ever needs web iframes.
    /// </remarks>
    /// <returns>1 when the navigation was refused here, 0 to let WebKit go on.</returns>
    [UnmanagedCallersOnly]
    private static int OnDecidePolicy(IntPtr view, IntPtr decision, int type, IntPtr data)
    {
        try
        {
            if (type > DecisionNewWindow)
                return 0;
            var request = webkit_navigation_action_get_request(webkit_navigation_policy_decision_get_navigation_action(decision));
            var uri = Marshal.PtrToStringUTF8(webkit_uri_request_get_uri(request)) ?? string.Empty;
            var scheme = uri.Split(':')[0].ToLowerInvariant();
            if (type != DecisionNewWindow && scheme is Scheme or "about")
                return 0;

            webkit_policy_decision_ignore(decision);
            if (scheme is "http" or "https" or "mailto")
                OS.ShellOpen(uri);
            return 1;
        }
        catch (Exception exception)
        {
            GD.PushError($"GdomUi: failed to check a navigation: {exception}");
            return 0;
        }
    }

    /// <summary>
    /// Answers a request for an <c>app://</c> URL from the content resolver of the view that made it.
    /// </summary>
    [UnmanagedCallersOnly]
    private static void OnSchemeRequest(IntPtr request, IntPtr data)
    {
        try
        {
            var content = new WebContent(404, "text/plain; charset=utf-8", "Not found"u8.ToArray());
            if (Views.TryGetValue(webkit_uri_scheme_request_get_web_view(request), out var backend))
            {
                var path = Marshal.PtrToStringUTF8(webkit_uri_scheme_request_get_path(request)) ?? "/";
                try
                {
                    content = backend._options.ResolveContent(Uri.UnescapeDataString(path));
                }
                catch (Exception exception)
                {
                    GD.PushError($"GdomUi: failed to serve {path}: {exception}");
                    content = new WebContent(500, "text/plain; charset=utf-8", "Internal error"u8.ToArray());
                }
            }

            var body = content.Body ?? [];
            IntPtr bytes;
            fixed (byte* start = body)
                bytes = g_bytes_new(start, (nuint)body.Length);
            var stream = g_memory_input_stream_new_from_bytes(bytes);
            g_bytes_unref(bytes);
            var response = webkit_uri_scheme_response_new(stream, body.Length);
            webkit_uri_scheme_response_set_status(response, (uint)content.Status, null);
            webkit_uri_scheme_response_set_content_type(response, content.MimeType ?? "application/octet-stream");
            webkit_uri_scheme_request_finish_with_response(request, response);
            g_object_unref(response);
            g_object_unref(stream);
        }
        catch (Exception exception)
        {
            GD.PushError($"GdomUi: failed to answer a request: {exception}");
        }
    }

    [LibraryImport(Gdk, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void gdk_set_allowed_backends(string backends);

    [LibraryImport(Gdk)]
    private static partial IntPtr gdk_window_get_display(IntPtr window);

    [LibraryImport(Gdk)]
    private static partial void gdk_display_sync(IntPtr display);

    [LibraryImport(Gdk)]
    private static partial IntPtr gdk_x11_display_get_xdisplay(IntPtr display);

    [LibraryImport(Gdk)]
    private static partial nuint gdk_x11_window_get_xid(IntPtr window);

    [LibraryImport(Gdk)]
    private static partial void gdk_x11_display_error_trap_push(IntPtr display);

    [LibraryImport(Gdk)]
    private static partial int gdk_x11_display_error_trap_pop(IntPtr display);

    [LibraryImport(Gdk)]
    private static partial void gdk_x11_display_error_trap_pop_ignored(IntPtr display);

    [LibraryImport(Gtk)]
    private static partial void gtk_disable_setlocale();

    [LibraryImport(Gtk)]
    private static partial int gtk_init_check(IntPtr argc, IntPtr argv);

    [LibraryImport(Gtk)]
    private static partial IntPtr gtk_window_new(int type);

    [LibraryImport(Gtk)]
    private static partial void gtk_window_resize(IntPtr window, int width, int height);

    [LibraryImport(Gtk)]
    private static partial void gtk_container_add(IntPtr container, IntPtr widget);

    [LibraryImport(Gtk)]
    private static partial void gtk_widget_realize(IntPtr widget);

    [LibraryImport(Gtk)]
    private static partial void gtk_widget_show(IntPtr widget);

    [LibraryImport(Gtk)]
    private static partial void gtk_widget_hide(IntPtr widget);

    [LibraryImport(Gtk)]
    private static partial void gtk_widget_grab_focus(IntPtr widget);

    [LibraryImport(Gtk)]
    private static partial void gtk_widget_destroy(IntPtr widget);

    [LibraryImport(Gtk)]
    private static partial IntPtr gtk_widget_get_window(IntPtr widget);

    [LibraryImport(Gtk)]
    private static partial int gtk_widget_get_scale_factor(IntPtr widget);

    [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nuint g_signal_connect_data(IntPtr instance, string signal, IntPtr handler, IntPtr data, IntPtr destroyData, int flags);

    [LibraryImport(GObject)]
    private static partial void g_object_unref(IntPtr instance);

    [LibraryImport(GLib)]
    private static partial int g_main_context_iteration(IntPtr context, int mayBlock);

    [LibraryImport(GLib)]
    private static partial void g_free(IntPtr memory);

    [LibraryImport(GLib)]
    private static partial IntPtr g_bytes_new(byte* data, nuint size);

    [LibraryImport(GLib)]
    private static partial void g_bytes_unref(IntPtr bytes);

    [LibraryImport(Gio)]
    private static partial IntPtr g_memory_input_stream_new_from_bytes(IntPtr bytes);

    [LibraryImport(JavaScriptCore)]
    private static partial IntPtr jsc_value_to_string(IntPtr value);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_javascript_result_get_js_value(IntPtr result);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_user_content_manager_new();

    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int webkit_user_content_manager_register_script_message_handler(IntPtr manager, string name);

    [LibraryImport(WebKit)]
    private static partial void webkit_user_content_manager_add_script(IntPtr manager, IntPtr script);

    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr webkit_user_script_new(string source, int injectedFrames, int injectionTime, IntPtr allowList, IntPtr blockList);

    [LibraryImport(WebKit)]
    private static partial void webkit_user_script_unref(IntPtr script);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_web_context_get_default();

    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void webkit_web_context_register_uri_scheme(IntPtr context, string scheme, IntPtr callback, IntPtr data, IntPtr destroyData);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_web_context_get_security_manager(IntPtr context);

    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void webkit_security_manager_register_uri_scheme_as_secure(IntPtr manager, string scheme);

    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void webkit_security_manager_register_uri_scheme_as_cors_enabled(IntPtr manager, string scheme);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_web_view_new_with_user_content_manager(IntPtr manager);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_web_view_get_settings(IntPtr view);

    [LibraryImport(WebKit)]
    private static partial void webkit_settings_set_enable_developer_extras(IntPtr settings, int enabled);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_web_view_get_uri(IntPtr view);

    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void webkit_web_view_load_uri(IntPtr view, string uri);

    [LibraryImport(WebKit)]
    private static partial void webkit_web_view_reload(IntPtr view);

    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void webkit_web_view_run_javascript(IntPtr view, string script, IntPtr cancellable, IntPtr callback, IntPtr data);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_navigation_policy_decision_get_navigation_action(IntPtr decision);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_navigation_action_get_request(IntPtr action);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_uri_request_get_uri(IntPtr request);

    [LibraryImport(WebKit)]
    private static partial void webkit_policy_decision_ignore(IntPtr decision);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_uri_scheme_request_get_web_view(IntPtr request);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_uri_scheme_request_get_path(IntPtr request);

    [LibraryImport(WebKit)]
    private static partial void webkit_uri_scheme_request_finish_with_response(IntPtr request, IntPtr response);

    [LibraryImport(WebKit)]
    private static partial IntPtr webkit_uri_scheme_response_new(IntPtr stream, long length);

    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void webkit_uri_scheme_response_set_status(IntPtr response, uint status, string? reason);

    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void webkit_uri_scheme_response_set_content_type(IntPtr response, string contentType);

    [LibraryImport(X11)]
    private static partial int XReparentWindow(IntPtr display, nuint window, nuint parent, int x, int y);

    [LibraryImport(X11)]
    private static partial int XSetInputFocus(IntPtr display, nuint window, int revertTo, nuint time);
}
