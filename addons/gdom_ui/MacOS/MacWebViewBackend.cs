using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Godot;

namespace Gdom.MacOS;

/// <summary>
/// A <c>WKWebView</c> added as a subview of the Godot window's content view, resized with it.
/// </summary>
/// <remarks>
/// Three Objective-C classes are defined at runtime with C# implementations: a <c>WKScriptMessageHandler</c>
/// that receives the bridge's <c>postMessage</c> calls on the <c>godot</c>, <c>godotConsole</c> and
/// <c>godotReady</c> channels, a <c>WKURLSchemeHandler</c> that serves the <c>app://</c> scheme, and a
/// <c>WKNavigationDelegate</c> that keeps the view on <c>app://</c> and reports navigations and crashes.
/// WebKit calls all of them on the main thread.
/// </remarks>
[SupportedOSPlatform("macos")]
internal sealed unsafe class MacWebViewBackend : IWebViewBackend
{
    /// <summary>
    /// The URL scheme served from Godot's file system.
    /// </summary>
    public const string Scheme = "app";

    /// <summary>
    /// The channel of page messages.
    /// </summary>
    private const string MessageChannel = "godot";

    /// <summary>
    /// The channel of forwarded console entries.
    /// </summary>
    private const string ConsoleChannel = "godotConsole";

    /// <summary>
    /// The channel a page uses to announce that it is ready.
    /// </summary>
    private const string ReadyChannel = "godotReady";

    /// <summary>
    /// Every channel the page can post to.
    /// </summary>
    private static readonly string[] Channels = [MessageChannel, ConsoleChannel, ReadyChannel];

    /// <summary>
    /// <c>NSViewWidthSizable | NSViewHeightSizable</c>: the view follows the size of its parent.
    /// </summary>
    private const nuint AutoresizeWidthAndHeight = 2 | 16;

    /// <summary>
    /// <c>WKUserScriptInjectionTimeAtDocumentStart</c>: the script runs before the page's own scripts.
    /// </summary>
    private const nint InjectAtDocumentStart = 0;

    /// <summary>
    /// <c>WKNavigationActionPolicyCancel</c>.
    /// </summary>
    private const nint PolicyCancel = 0;

    /// <summary>
    /// <c>WKNavigationActionPolicyAllow</c>.
    /// </summary>
    private const nint PolicyAllow = 1;

    /// <summary>
    /// Backends by the native handler objects they own, so a callback finds its backend.
    /// </summary>
    private static readonly Dictionary<IntPtr, MacWebViewBackend> Instances = new();

    /// <summary>
    /// The Objective-C class that receives page messages, created once.
    /// </summary>
    private static IntPtr _messageHandlerClass;

    /// <summary>
    /// The Objective-C class that serves <c>app://</c>, created once.
    /// </summary>
    private static IntPtr _schemeHandlerClass;

    /// <summary>
    /// The Objective-C class that decides navigations, created once.
    /// </summary>
    private static IntPtr _navigationDelegateClass;

    /// <summary>
    /// The window handle, bridge script and content resolver.
    /// </summary>
    private readonly WebViewBackendOptions _options;

    /// <summary>
    /// The content view of the game's window.
    /// </summary>
    private IntPtr _contentView;

    /// <summary>
    /// The <c>WKWebView</c>.
    /// </summary>
    private IntPtr _webView;

    /// <summary>
    /// The <c>WKUserContentController</c> that holds the bridge script and the channels.
    /// </summary>
    private IntPtr _contentController;

    /// <summary>
    /// This backend's instance of the message handler class.
    /// </summary>
    private IntPtr _messageHandler;

    /// <summary>
    /// This backend's instance of the scheme handler class.
    /// </summary>
    private IntPtr _schemeHandler;

    /// <summary>
    /// This backend's instance of the navigation delegate class.
    /// </summary>
    private IntPtr _navigationDelegate;

    /// <summary>
    /// Whether <see cref="Dispose"/> has run.
    /// </summary>
    private bool _disposed;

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
    /// <param name="options">The window handle, bridge script and content resolver.</param>
    /// <exception cref="InvalidOperationException">The window handle is not a usable <c>NSWindow</c>.</exception>
    public MacWebViewBackend(WebViewBackendOptions options)
    {
        _options = options;
        ObjC.EnsureWebKitLoaded();
        EnsureClasses();

        using var pool = ObjC.Pool();
        var window = (IntPtr)options.WindowHandle;
        _contentView = ObjC.Retain(window != IntPtr.Zero ? ObjC.Send(window, "contentView") : IntPtr.Zero);
        if (_contentView == IntPtr.Zero)
            throw new InvalidOperationException("The Godot window has no native content view.");

        _messageHandler = ObjC.New(_messageHandlerClass);
        _schemeHandler = ObjC.New(_schemeHandlerClass);
        _navigationDelegate = ObjC.New(_navigationDelegateClass);
        Instances[_messageHandler] = this;
        Instances[_schemeHandler] = this;
        Instances[_navigationDelegate] = this;

        var configuration = ObjC.New(ObjC.Class("WKWebViewConfiguration"));
        _contentController = ObjC.Retain(ObjC.Send(configuration, "userContentController"));
        foreach (var channel in Channels)
            ObjC.Send(_contentController, "addScriptMessageHandler:name:", _messageHandler, ObjC.String(channel));

        var userScript = ObjC.InitUserScript(ObjC.Alloc("WKUserScript"), ObjC.String(options.BridgeScript), InjectAtDocumentStart, true);
        ObjC.Send(_contentController, "addUserScript:", userScript);
        ObjC.Release(userScript);

        ObjC.Send(configuration, "setURLSchemeHandler:forURLScheme:", _schemeHandler, ObjC.String(Scheme));

        var webViewClass = ObjC.Class("WKWebView");
        var inspectable = ObjC.SendReturnsBool(webViewClass, "instancesRespondToSelector:", ObjC.Selector("setInspectable:"));
        if (options.DeveloperTools && !inspectable)
        {
            var preferences = ObjC.Send(configuration, "preferences");
            if (ObjC.RespondsTo(preferences, "_setDeveloperExtrasEnabled:") || ObjC.RespondsTo(preferences, "setDeveloperExtrasEnabled:"))
                ObjC.Send(preferences, "setValue:forKey:", ObjC.Bool(true), ObjC.String("developerExtrasEnabled"));
        }

        _webView = ObjC.InitWithFrame(ObjC.Alloc("WKWebView"), ObjC.Bounds(_contentView), configuration);
        ObjC.Release(configuration);

        ObjC.Send(_webView, "setNavigationDelegate:", _navigationDelegate);
        ObjC.SendUInt(_webView, "setAutoresizingMask:", AutoresizeWidthAndHeight);
        if (options.TransparentBackground)
        {
            if (ObjC.RespondsTo(_webView, "_setDrawsBackground:") || ObjC.RespondsTo(_webView, "setDrawsBackground:"))
                ObjC.Send(_webView, "setValue:forKey:", ObjC.Bool(false), ObjC.String("drawsBackground"));
            else
                GD.PushWarning("GdomUi: this macOS version cannot make the web view transparent.");
        }
        if (options.DeveloperTools && inspectable)
            ObjC.SendBool(_webView, "setInspectable:", true);

        ObjC.SendBool(_webView, "setHidden:", true);
        ObjC.Send(_contentView, "addSubview:", _webView);
    }

    /// <inheritdoc/>
    public string CurrentUrl
    {
        get
        {
            ThrowIfDisposed();
            using var pool = ObjC.Pool();
            var url = ObjC.Send(_webView, "URL");
            return url == IntPtr.Zero ? string.Empty : ObjC.ToManagedString(ObjC.Send(url, "absoluteString"));
        }
    }

    /// <inheritdoc/>
    public void Load(string url)
    {
        ThrowIfDisposed();
        using var pool = ObjC.Pool();
        var nsUrl = ObjC.Send(ObjC.Class("NSURL"), "URLWithString:", ObjC.String(url));
        if (nsUrl == IntPtr.Zero)
            throw new ArgumentException($"'{url}' is not a valid URL.", nameof(url));
        ObjC.Send(_webView, "loadRequest:", ObjC.Send(ObjC.Class("NSURLRequest"), "requestWithURL:", nsUrl));
    }

    /// <inheritdoc/>
    public void Reload()
    {
        ThrowIfDisposed();
        using var pool = ObjC.Pool();
        ObjC.Send(_webView, "reload");
    }

    /// <inheritdoc/>
    public void EvaluateJavaScript(string script)
    {
        ThrowIfDisposed();
        using var pool = ObjC.Pool();
        ObjC.Send(_webView, "evaluateJavaScript:completionHandler:", ObjC.String(script), IntPtr.Zero);
    }

    /// <inheritdoc/>
    public void SetVisible(bool visible)
    {
        ThrowIfDisposed();
        using var pool = ObjC.Pool();
        ObjC.SendBool(_webView, "setHidden:", !visible);
        var window = ObjC.Send(_contentView, "window");
        if (window != IntPtr.Zero)
            ObjC.Send(window, "makeFirstResponder:", visible ? _webView : _contentView);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Does nothing: the view resizes with the window through its autoresizing mask.
    /// </remarks>
    public void Resize(int width, int height)
    {
    }

    /// <summary>
    /// Detaches and releases the web view and its handlers.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        using var pool = ObjC.Pool();
        Instances.Remove(_messageHandler);
        Instances.Remove(_schemeHandler);
        Instances.Remove(_navigationDelegate);
        foreach (var channel in Channels)
            ObjC.Send(_contentController, "removeScriptMessageHandlerForName:", ObjC.String(channel));
        ObjC.Send(_webView, "setNavigationDelegate:", IntPtr.Zero);
        ObjC.Send(_webView, "removeFromSuperview");
        ObjC.Release(_webView);
        ObjC.Release(_contentController);
        ObjC.Release(_messageHandler);
        ObjC.Release(_schemeHandler);
        ObjC.Release(_navigationDelegate);
        ObjC.Release(_contentView);
        _webView = _contentController = _messageHandler = _schemeHandler = _navigationDelegate = _contentView = IntPtr.Zero;
    }

    /// <summary>
    /// Throws when the backend has been disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Always, once disposed.</exception>
    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    /// <summary>
    /// Defines the handler classes once per process, rebinding them to this assembly's callbacks.
    /// </summary>
    private static void EnsureClasses()
    {
        _messageHandlerClass = ObjC.DefineClass(
            "GdomMessageHandler",
            "WKScriptMessageHandler",
            ("userContentController:didReceiveScriptMessage:",
                (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, void>)&OnScriptMessage, "v@:@@"));
        _schemeHandlerClass = ObjC.DefineClass(
            "GdomSchemeHandler",
            "WKURLSchemeHandler",
            ("webView:startURLSchemeTask:",
                (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, void>)&OnStartSchemeTask, "v@:@@"),
            ("webView:stopURLSchemeTask:",
                (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, void>)&OnStopSchemeTask, "v@:@@"));
        _navigationDelegateClass = ObjC.DefineClass(
            "GdomNavigationDelegate",
            "WKNavigationDelegate",
            ("webView:decidePolicyForNavigationAction:decisionHandler:",
                (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr, void>)&OnDecidePolicy, "v@:@@@?"),
            ("webView:didStartProvisionalNavigation:",
                (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, void>)&OnProvisionalStart, "v@:@@"),
            ("webView:didCommitNavigation:",
                (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, void>)&OnCommit, "v@:@@"),
            ("webView:didFailProvisionalNavigation:withError:",
                (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr, void>)&OnProvisionalFail, "v@:@@@"),
            ("webViewWebContentProcessDidTerminate:",
                (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&OnContentProcessTerminated, "v@:@"));
    }

    /// <summary>
    /// Runs a callback from WebKit, reporting any exception instead of letting it reach native code.
    /// </summary>
    /// <param name="self">The handler instance WebKit called.</param>
    /// <param name="what">What was being handled, for the error message.</param>
    /// <param name="action">The work to do with the owning backend.</param>
    private static void Guard(IntPtr self, string what, Action<MacWebViewBackend> action)
    {
        try
        {
            if (Instances.TryGetValue(self, out var backend))
                action(backend);
        }
        catch (Exception exception)
        {
            GD.PushError($"GdomUi: failed to handle {what}: {exception}");
        }
    }

    /// <summary>
    /// Implements <c>userContentController:didReceiveScriptMessage:</c>, ignoring frames not served from <c>app://</c>.
    /// </summary>
    /// <param name="self">The handler instance.</param>
    /// <param name="selector">The selector being called.</param>
    /// <param name="controller">The <c>WKUserContentController</c>.</param>
    /// <param name="message">The <c>WKScriptMessage</c>.</param>
    [UnmanagedCallersOnly]
    private static void OnScriptMessage(IntPtr self, IntPtr selector, IntPtr controller, IntPtr message) => Guard(self, "a page message", backend =>
    {
        var origin = ObjC.Send(ObjC.Send(message, "frameInfo"), "securityOrigin");
        if (ObjC.ToManagedString(ObjC.Send(origin, "protocol")) != Scheme)
            return;
        var channel = ObjC.ToManagedString(ObjC.Send(message, "name"));
        var body = ObjC.ToManagedString(ObjC.Send(message, "body"));
        switch (channel)
        {
            case MessageChannel:
                backend.MessageReceived?.Invoke(body);
                break;
            case ConsoleChannel:
                backend.ConsoleReceived?.Invoke(body);
                break;
            case ReadyChannel:
                backend.PageReady?.Invoke();
                break;
        }
    });

    /// <summary>
    /// Implements <c>webView:startURLSchemeTask:</c> by answering synchronously from the content resolver.
    /// </summary>
    /// <param name="self">The handler instance.</param>
    /// <param name="selector">The selector being called.</param>
    /// <param name="webView">The requesting web view.</param>
    /// <param name="task">The <c>WKURLSchemeTask</c>.</param>
    [UnmanagedCallersOnly]
    private static void OnStartSchemeTask(IntPtr self, IntPtr selector, IntPtr webView, IntPtr task)
    {
        try
        {
            if (!Instances.TryGetValue(self, out var backend))
            {
                ObjC.Send(task, "didFailWithError:", ObjC.Error("GdomUi", -1));
                return;
            }

            var url = ObjC.Send(ObjC.Send(task, "request"), "URL");
            WebContent content;
            try
            {
                content = backend._options.ResolveContent(ObjC.ToManagedString(ObjC.Send(url, "path")));
            }
            catch (Exception exception)
            {
                GD.PushError($"GdomUi: failed to serve {ObjC.ToManagedString(ObjC.Send(url, "absoluteString"))}: {exception}");
                content = new WebContent(500, "text/plain; charset=utf-8", "Internal error"u8.ToArray());
            }

            var body = content.Body ?? [];
            var fields = new List<KeyValuePair<string, string>>
            {
                new("Content-Type", content.MimeType ?? "application/octet-stream"),
                new("Content-Length", body.Length.ToString()),
                new("Cache-Control", "no-store"),
            };
            if (content.CrossOrigin)
                fields.Add(new("Access-Control-Allow-Origin", "*"));
            var headers = ObjC.Dictionary(fields);
            var response = ObjC.InitHttpResponse(ObjC.Alloc("NSHTTPURLResponse"), url, content.Status, ObjC.String("HTTP/1.1"), headers);
            ObjC.Send(task, "didReceiveResponse:", response);
            ObjC.Release(response);
            ObjC.Send(task, "didReceiveData:", ObjC.Data(body));
            ObjC.Send(task, "didFinish");
        }
        catch (Exception exception)
        {
            GD.PushError($"GdomUi: failed to answer a request: {exception}");
        }
    }

    /// <summary>
    /// Implements <c>webView:stopURLSchemeTask:</c>; nothing to cancel because tasks finish synchronously.
    /// </summary>
    /// <param name="self">The handler instance.</param>
    /// <param name="selector">The selector being called.</param>
    /// <param name="webView">The requesting web view.</param>
    /// <param name="task">The <c>WKURLSchemeTask</c>.</param>
    [UnmanagedCallersOnly]
    private static void OnStopSchemeTask(IntPtr self, IntPtr selector, IntPtr webView, IntPtr task)
    {
    }

    /// <summary>
    /// Implements <c>webView:decidePolicyForNavigationAction:decisionHandler:</c>: allows <c>app://</c> and
    /// <c>about:</c>, opens web links in the system browser and blocks everything else in the main frame.
    /// </summary>
    /// <param name="self">The delegate instance.</param>
    /// <param name="selector">The selector being called.</param>
    /// <param name="webView">The web view.</param>
    /// <param name="action">The <c>WKNavigationAction</c>.</param>
    /// <param name="decisionHandler">The block to call with the policy.</param>
    [UnmanagedCallersOnly]
    private static void OnDecidePolicy(IntPtr self, IntPtr selector, IntPtr webView, IntPtr action, IntPtr decisionHandler)
    {
        var policy = PolicyCancel;
        try
        {
            var url = ObjC.Send(ObjC.Send(action, "request"), "URL");
            var scheme = ObjC.ToManagedString(ObjC.Send(url, "scheme")).ToLowerInvariant();
            var targetFrame = ObjC.Send(action, "targetFrame");
            var mainFrame = targetFrame == IntPtr.Zero || ObjC.SendReturnsBool(targetFrame, "isMainFrame");
            if (scheme is Scheme or "about" || !mainFrame)
                policy = PolicyAllow;
            else if (scheme is "http" or "https" or "mailto")
                ObjC.Send(ObjC.Send(ObjC.Class("NSWorkspace"), "sharedWorkspace"), "openURL:", url);
        }
        catch (Exception exception)
        {
            GD.PushError($"GdomUi: failed to check a navigation: {exception}");
        }
        ObjC.InvokeBlock(decisionHandler, policy);
    }

    /// <summary>
    /// Implements <c>webView:didStartProvisionalNavigation:</c>.
    /// </summary>
    /// <param name="self">The delegate instance.</param>
    /// <param name="selector">The selector being called.</param>
    /// <param name="webView">The web view.</param>
    /// <param name="navigation">The <c>WKNavigation</c>.</param>
    [UnmanagedCallersOnly]
    private static void OnProvisionalStart(IntPtr self, IntPtr selector, IntPtr webView, IntPtr navigation) =>
        Guard(self, "a navigation start", backend => backend.NavigationStarted?.Invoke());

    /// <summary>
    /// Implements <c>webView:didCommitNavigation:</c>.
    /// </summary>
    /// <param name="self">The delegate instance.</param>
    /// <param name="selector">The selector being called.</param>
    /// <param name="webView">The web view.</param>
    /// <param name="navigation">The <c>WKNavigation</c>.</param>
    [UnmanagedCallersOnly]
    private static void OnCommit(IntPtr self, IntPtr selector, IntPtr webView, IntPtr navigation) =>
        Guard(self, "a navigation commit", backend => backend.NavigationCommitted?.Invoke());

    /// <summary>
    /// Implements <c>webView:didFailProvisionalNavigation:withError:</c>.
    /// </summary>
    /// <param name="self">The delegate instance.</param>
    /// <param name="selector">The selector being called.</param>
    /// <param name="webView">The web view.</param>
    /// <param name="navigation">The <c>WKNavigation</c>.</param>
    /// <param name="error">The <c>NSError</c>.</param>
    [UnmanagedCallersOnly]
    private static void OnProvisionalFail(IntPtr self, IntPtr selector, IntPtr webView, IntPtr navigation, IntPtr error) =>
        Guard(self, "a failed navigation", backend => backend.NavigationFailed?.Invoke());

    /// <summary>
    /// Implements <c>webViewWebContentProcessDidTerminate:</c>.
    /// </summary>
    /// <param name="self">The delegate instance.</param>
    /// <param name="selector">The selector being called.</param>
    /// <param name="webView">The web view whose page process died.</param>
    [UnmanagedCallersOnly]
    private static void OnContentProcessTerminated(IntPtr self, IntPtr selector, IntPtr webView) =>
        Guard(self, "a crashed page", backend => backend.ContentProcessTerminated?.Invoke());
}
