using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;
using Gdom.MacOS;

namespace Gdom;

/// <summary>
/// Shows an HTML interface in a native web view laid over the game window and carries raw string messages
/// between it and the game.
/// </summary>
/// <remarks>
/// <para>
/// Pages are served from <see cref="ContentRoot"/> under <c>app://ui/</c>, so a built front end can be dropped
/// into the project as-is. Every page gets <c>window.godotHost.post(text)</c>, which raises
/// <see cref="MessageReceived"/>; <see cref="Post"/> calls <c>window.__godotReceive(text)</c> in the page.
/// This node does not interpret the text; <see cref="UiRouter"/> adds optional typed requests, replies and events on top.
/// Console output is forwarded to Godot's output.
/// </para>
/// <para>
/// Every page also gets <c>window.gdom</c>: <c>gdom.storage</c> reads and writes <see cref="Storage"/>, and
/// gamepad input is forwarded to the page as <c>gdom:gamepad</c> events while the view is shown.
/// </para>
/// <para>
/// Exported games do not contain raw web files, so each file is looked up first under <see cref="ContentRoot"/>
/// and then as an assembly resource named <c>GdomUi:</c> followed by its <c>res://</c> path, which the
/// project's <c>.csproj</c> embeds from the built front end.
/// </para>
/// <para>
/// <see cref="Mount"/> serves one more folder under a URL prefix, so the page can read files the game creates or
/// downloads while it runs with <c>fetch</c>, <c>&lt;img&gt;</c> and the like, on the same origin. After
/// <c>Mount("data", "user://downloads")</c>, <c>app://ui/data/file.json</c> is <c>user://downloads/file.json</c>.
/// A mounted folder is read-only, is read from disk on every request, hides a folder of the same name in
/// <see cref="ContentRoot"/>, and answers 404 for a missing file instead of serving <see cref="StartPage"/>.
/// </para>
/// <para>
/// The view is native, so it always draws above the game and covers the whole window. Hide it with
/// <see cref="HideUi"/> while the game itself needs the screen. macOS, Windows and Linux on X11 are supported; on other
/// platforms <see cref="IsSupported"/> is false and every call is ignored. Only <c>app://</c> pages are shown
/// in the view; web links open in the system browser.
/// </para>
/// </remarks>
[GlobalClass]
public partial class GdomUi : Node, IUiHost
{
	/// <summary>
	/// The origin pages are served from.
	/// </summary>
	public const string Origin = "app://ui/";

	/// <summary>
	/// The prefix of assembly resource names that hold web files for exported games.
	/// </summary>
	public const string EmbeddedResourcePrefix = "GdomUi:";

	/// <summary>
	/// The name of the embedded resource that holds the injected bridge script.
	/// </summary>
	private const string BridgeResourceName = "GdomUi.bridge.js";

	/// <summary>
	/// Scripts that wait for the current page to become ready.
	/// </summary>
	private readonly List<string> _queuedScripts = new();

	/// <summary>
	/// Page messages that wait for the first <see cref="MessageReceived"/> handler.
	/// </summary>
	private readonly List<string> _pendingIncoming = new();

	/// <summary>
	/// The handlers of <see cref="MessageReceived"/>.
	/// </summary>
	private Action<string>? _messageReceived;

	/// <summary>
	/// The storage, created the first time it is used.
	/// </summary>
	private UiStorage? _storage;

	/// <summary>
	/// The native web view, or <see langword="null"/> outside the tree and on unsupported platforms.
	/// </summary>
	private IWebViewBackend? _backend;

	/// <summary>
	/// The page asked for with <see cref="Navigate"/> before the node entered the tree.
	/// </summary>
	private string? _pendingPage;

	/// <summary>
	/// The last <see cref="SetUiVisible"/> call, which overrides <see cref="ShowOnReady"/>. <see langword="null"/> until the first call.
	/// </summary>
	private bool? _visibilityRequest;

	/// <summary>
	/// Whether a page has become ready since the node entered the tree. The view stays hidden until then.
	/// </summary>
	private bool _hasShownPage;

	/// <summary>
	/// Whether a navigation was asked for and has not committed yet, so a ready signal still belongs to the old page.
	/// </summary>
	private bool _awaitingNavigation;

	/// <summary>
	/// Whether the document in the view has announced that it is ready.
	/// </summary>
	private bool _documentReady;

	/// <summary>
	/// Whether no web view could be created, so every call is ignored.
	/// </summary>
	private bool _unsupported;

	/// <summary>
	/// The mounted folders by URL prefix. Replaced by a new copy on every change and never altered in place,
	/// because <see cref="ResolveContent"/> reads it from the web view's callback.
	/// </summary>
	private volatile Dictionary<string, string> _mounts = new(StringComparer.Ordinal);

	/// <summary>
	/// Gets or sets the folder pages are served from, such as <c>res://ui</c>.
	/// </summary>
	[Export(PropertyHint.Dir)]
	public string ContentRoot { get; set; } = "res://ui";

	/// <summary>
	/// Gets or sets the page loaded on start, relative to <see cref="ContentRoot"/>. It is also served for
	/// unknown paths without an extension, so client-side routers work.
	/// </summary>
	[Export]
	public string StartPage { get; set; } = "index.html";

	/// <summary>
	/// Gets or sets whether the view appears as soon as the start page has loaded, unless
	/// <see cref="ShowUi"/> or <see cref="HideUi"/> said otherwise.
	/// </summary>
	[Export]
	public bool ShowOnReady { get; set; } = true;

	/// <summary>
	/// Gets or sets whether transparent parts of the page show the game behind it. Read when the node enters the tree.
	/// </summary>
	[Export]
	public bool TransparentBackground { get; set; }

	/// <summary>
	/// Gets or sets whether the web inspector is available (right click, Inspect Element). Always off in release builds.
	/// </summary>
	[Export]
	public bool DeveloperTools { get; set; } = true;

	/// <summary>
	/// Gets or sets the file that <c>gdom.storage</c> and <see cref="Storage"/> keep their values in. Read the
	/// first time the storage is used.
	/// </summary>
	[Export]
	public string StoragePath { get; set; } = "user://gdom_storage.json";

	/// <summary>
	/// Gets or sets whether gamepad buttons and axes are sent to the page as <c>gdom:gamepad</c> events while the
	/// view is shown. Godot keeps receiving the gamepad either way.
	/// </summary>
	[Export]
	public bool ForwardGamepad { get; set; } = true;

	/// <summary>
	/// Gets the storage the page uses as <c>gdom.storage</c>, so the game can read and write the same values.
	/// </summary>
	/// <remarks>
	/// Nodes that share a <see cref="StoragePath"/> each keep their own copy in memory and would overwrite each
	/// other. Give each node its own file, or use one node.
	/// </remarks>
	public UiStorage Storage => _storage ??= new UiStorage(ProjectSettings.GlobalizePath(StoragePath));

	/// <summary>
	/// Raised on the main thread with the text of each <c>window.godotHost.post</c> call. Messages that arrive
	/// before the first handler is added are kept and delivered to it.
	/// </summary>
	public event Action<string>? MessageReceived
	{
		add
		{
			_messageReceived += value;
			if (_pendingIncoming.Count > 0)
				Callable.From(FlushIncoming).CallDeferred();
		}
		remove => _messageReceived -= value;
	}

	/// <summary>
	/// Raised on the main thread each time a page has loaded and its bridge is ready.
	/// </summary>
	public event Action? PageReady;

	/// <summary>
	/// Gets whether a native web view is available on this platform.
	/// </summary>
	public bool IsSupported => _backend is not null;

	/// <summary>
	/// Gets whether the current page has loaded and can receive messages right away.
	/// </summary>
	public bool IsPageReady { get; private set; }

	/// <summary>
	/// Gets whether the view is currently shown.
	/// </summary>
	public bool IsUiVisible { get; private set; }

	/// <summary>
	/// Creates the native view and loads the start page, each time the node enters the tree.
	/// </summary>
	/// <remarks>
	/// Without a web view, the messages queued so far are dropped: nothing will ever read the queue, so it must
	/// not grow.
	/// </remarks>
	public override void _EnterTree()
	{
		if (_backend is not null)
			return;
		_backend = CreateBackend();
		if (_backend is null)
		{
			_unsupported = true;
			_queuedScripts.Clear();
			return;
		}

		var backend = _backend;
		backend.MessageReceived += text => Defer(backend, () => DeliverIncoming(text));
		backend.ConsoleReceived += json => Defer(backend, () => HandleConsole(json));
		backend.PageReady += () => Defer(backend, OnPageReady);
		backend.NavigationStarted += () => Defer(backend, OnNavigationStarted);
		backend.NavigationCommitted += () => Defer(backend, () => _documentReady = false);
		backend.NavigationFailed += () => Defer(backend, OnNavigationFailed);
		backend.ContentProcessTerminated += () => Defer(backend, OnContentProcessTerminated);

		GetWindow().SizeChanged += OnWindowSizeChanged;
		OnWindowSizeChanged();

		var page = _pendingPage ?? StartPage;
		_pendingPage = null;
		Navigate(page);
	}

	/// <summary>
	/// Destroys the native view and drops messages queued for its page.
	/// </summary>
	public override void _ExitTree()
	{
		if (_backend is not null)
			GetWindow().SizeChanged -= OnWindowSizeChanged;
		_backend?.Dispose();
		_backend = null;
		_unsupported = false;
		_queuedScripts.Clear();
		IsPageReady = false;
		IsUiVisible = false;
		_hasShownPage = false;
		_awaitingNavigation = false;
		_documentReady = false;
	}

	/// <summary>
	/// Sends gamepad input to the page while the view is shown and <see cref="ForwardGamepad"/> is on.
	/// </summary>
	/// <remarks>
	/// The web view takes the keyboard and the mouse, but Godot still receives the gamepad, so this is how a page
	/// reads it on every platform. Each event runs one script in the page; a stick that moves sends one event a
	/// frame. A paused tree stops this method unless the node's process mode is <c>Always</c>.
	/// </remarks>
	/// <param name="event">The input event.</param>
	public override void _Input(InputEvent @event)
	{
		if (!ForwardGamepad || _backend is null || !IsUiVisible || !IsPageReady)
			return;
		var detail = @event switch
		{
			InputEventJoypadButton button => JsonSerializer.Serialize(new
			{
				type = "button",
				device = button.Device,
				index = (int)button.ButtonIndex,
				pressed = button.Pressed,
				value = button.Pressed ? 1f : 0f,
			}),
			InputEventJoypadMotion motion => JsonSerializer.Serialize(new
			{
				type = "axis",
				device = motion.Device,
				index = (int)motion.Axis,
				pressed = Mathf.Abs(motion.AxisValue) >= 0.5f,
				value = motion.AxisValue,
			}),
			_ => null,
		};
		if (detail is not null)
			_backend.EvaluateJavaScript($"window.dispatchEvent(new CustomEvent('gdom:gamepad',{{detail:{detail}}}))");
	}

	/// <summary>
	/// Shows the view above the game and gives it keyboard focus, as soon as a page has loaded.
	/// </summary>
	public void ShowUi() => SetUiVisible(true);

	/// <summary>
	/// Hides the view and returns keyboard focus to the game. The page keeps running in the background.
	/// </summary>
	public void HideUi() => SetUiVisible(false);

	/// <inheritdoc />
	void IUiHost.SetVisible(bool visible) => SetUiVisible(visible);

	/// <summary>
	/// Shows or hides the view. Showing waits until the first page has loaded, so the game is never covered
	/// by an empty view; the request is kept if the node has not entered the tree yet.
	/// </summary>
	/// <param name="visible"><see langword="true"/> to show it above the game with keyboard focus.</param>
	public void SetUiVisible(bool visible)
	{
		_visibilityRequest = visible;
		ApplyVisibility();
	}

	/// <summary>
	/// Loads another page from <see cref="ContentRoot"/>. Messages still queued for the previous page are dropped.
	/// </summary>
	/// <param name="page">A path relative to the content root; may include a query string or fragment.</param>
	public void Navigate(string page)
	{
		if (_backend is null)
		{
			_pendingPage = page;
			return;
		}

		var url = Origin + page.TrimStart('/');
		if (IsSameDocument(url, _backend.CurrentUrl))
		{
			_backend.Load(url);
			return;
		}

		_queuedScripts.Clear();
		IsPageReady = false;
		_awaitingNavigation = true;
		_backend.Load(url);
	}

	/// <summary>
	/// Delivers text to the page's <c>window.__godotReceive</c>. Messages posted before the page is ready,
	/// including before the node enters the tree, are queued and delivered in order once it is; without a web view
	/// they are dropped.
	/// </summary>
	/// <param name="text">The message, usually serialized JSON.</param>
	public void Post(string text)
	{
		if (_unsupported)
			return;
		var script = $"window.__godotReceive ? window.__godotReceive({JsonSerializer.Serialize(text)}) : console.warn('GdomUi: the page has no window.__godotReceive; a message was dropped.');";
		if (_backend is not null && IsPageReady)
			_backend.EvaluateJavaScript(script);
		else
			_queuedScripts.Add(script);
	}

	/// <summary>
	/// Runs JavaScript in the current page without waiting for a result.
	/// </summary>
	/// <param name="script">The script source.</param>
	public void EvaluateJavaScript(string script) => _backend?.EvaluateJavaScript(script);

	/// <summary>
	/// Serves a folder under a URL prefix, so <c>app://ui/</c> followed by the prefix and a file path reads that
	/// file from the folder. Works before the node enters the tree and at any time after.
	/// </summary>
	/// <remarks>
	/// <para>
	/// While mounted, the prefix hides a folder of the same name in <see cref="ContentRoot"/>. Files are read
	/// from disk on every request, never from the assembly, and a missing file is a 404 even without an
	/// extension. The page can only read the folder, and pages of other origins, such as a web page in an
	/// iframe, cannot read it at all. Symbolic links and junctions inside the folder are not followed: a path
	/// through one is a 404. The folder itself may be a link.
	/// </para>
	/// <para>
	/// A request that arrives while the game is writing a file gets whatever is on disk at that moment, so
	/// write to a temporary file and rename it over the final one. A file that exists and cannot be read is a 500.
	/// </para>
	/// </remarks>
	/// <param name="urlPrefix">A single path segment, such as <c>data</c>. Slashes at either end are ignored.</param>
	/// <param name="folder">The folder to serve: a <c>user://</c> or <c>res://</c> path, or an absolute path.</param>
	/// <exception cref="ArgumentException">
	/// <paramref name="urlPrefix"/> is empty, has a slash in the middle or is <c>..</c>, or
	/// <paramref name="folder"/> is empty.
	/// </exception>
	public void Mount(string urlPrefix, string folder)
	{
		var prefix = (urlPrefix ?? "").Trim('/');
		if (prefix.Length == 0 || prefix.Contains('/') || prefix == "..")
			throw new ArgumentException($"'{urlPrefix}' is not a single path segment.", nameof(urlPrefix));
		if (string.IsNullOrEmpty(folder))
			throw new ArgumentException("The folder is empty.", nameof(folder));
		_mounts = new Dictionary<string, string>(_mounts, StringComparer.Ordinal) { [prefix] = folder };
	}

	/// <summary>
	/// Stops serving the folder mounted under a URL prefix, so the prefix is looked up in
	/// <see cref="ContentRoot"/> again.
	/// </summary>
	/// <param name="urlPrefix">The prefix given to <see cref="Mount"/>. Slashes at either end are ignored.</param>
	/// <returns><see langword="true"/> when the prefix was mounted.</returns>
	public bool Unmount(string urlPrefix)
	{
		var prefix = (urlPrefix ?? "").Trim('/');
		var mounts = new Dictionary<string, string>(_mounts, StringComparer.Ordinal);
		if (!mounts.Remove(prefix))
			return false;
		_mounts = mounts;
		return true;
	}

	/// <summary>
	/// Creates the native backend for the current platform.
	/// </summary>
	/// <remarks>
	/// A headless run has no window to attach to and expects none, so it gets no backend and no warning.
	/// Windows is the only platform whose view works inside the editor's embedded game window. On macOS an
	/// embedded game has no native window at all, so it gets no backend and a warning; on Linux a warning is
	/// written and creation is still tried.
	/// </remarks>
	/// <returns>The backend, or <see langword="null"/> when the platform is unsupported or creation failed.</returns>
	private IWebViewBackend? CreateBackend()
	{
		var linux = OperatingSystem.IsLinux() && DisplayServer.GetName() == "X11";
		var windows = false;
#if GODOT_WINDOWS
		windows = OperatingSystem.IsWindows();
#endif
		if (DisplayServer.GetName() == "headless")
			return null;
		if (!OperatingSystem.IsMacOS() && !windows && !linux)
		{
			GD.PushWarning($"GdomUi: native web views are not supported on {OS.GetName()} ({DisplayServer.GetName()}).");
			return null;
		}
		if (Engine.IsEmbeddedInEditor() && OperatingSystem.IsMacOS())
		{
			GD.PushWarning("GdomUi: the game is embedded in the editor, where macOS gives it no native window to hold the web view, so the UI is disabled. Turn off 'Embed Game on Next Play' in the Game dock and run again.");
			return null;
		}
		if (Engine.IsEmbeddedInEditor() && !windows)
			GD.PushWarning("GdomUi: the game is embedded in the editor, where the native web view may not appear or get input. Turn off 'Embed Game on Next Play' in the Game dock to use it.");

		try
		{
			var options = new WebViewBackendOptions(
				DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, GetWindow().GetWindowId()),
				LoadBridgeScript(),
				ResolveContent,
				TransparentBackground,
				DeveloperTools && OS.IsDebugBuild());
			if (OperatingSystem.IsMacOS())
				return new MacWebViewBackend(options);
#if GODOT_WINDOWS
			if (OperatingSystem.IsWindows())
				return new Windows.WindowsWebViewBackend(options);
#endif
			if (OperatingSystem.IsLinux())
				return new Linux.LinuxWebViewBackend(options);
		}
		catch (Exception exception)
		{
			GD.PushError($"GdomUi: could not create the web view: {exception.Message}");
		}
		return null;
	}

	/// <summary>
	/// Keeps the view as large as the window.
	/// </summary>
	private void OnWindowSizeChanged()
	{
		var size = GetWindow().Size;
		_backend?.Resize(size.X, size.Y);
	}

	/// <summary>
	/// Runs a backend event on the main thread, in arrival order, unless the node or that backend is gone.
	/// </summary>
	/// <param name="backend">The backend that raised the event.</param>
	/// <param name="action">The handler.</param>
	private void Defer(IWebViewBackend backend, Action action) =>
		Callable.From(() =>
		{
			if (IsInstanceValid(this) && ReferenceEquals(_backend, backend))
				action();
		}).CallDeferred();

	/// <summary>
	/// Shows the view when requested and a page has been shown, or hides it.
	/// </summary>
	private void ApplyVisibility()
	{
		var visible = _backend is not null && _hasShownPage && (_visibilityRequest ?? ShowOnReady);
		if (_backend is null || visible == IsUiVisible)
			return;
		_backend.SetVisible(visible);
		IsUiVisible = visible;
	}

	/// <summary>
	/// Passes a page message to the handlers, or keeps it until one is added.
	/// </summary>
	/// <remarks>
	/// Calls from the injected bridge to the addon itself, such as <c>gdom.storage.get</c>, are answered here and
	/// never reach the handlers.
	/// </remarks>
	/// <param name="text">The message text.</param>
	private void DeliverIncoming(string text)
	{
		if (text.StartsWith(UiHostCalls.Prefix, StringComparison.Ordinal))
		{
			var answer = UiHostCalls.Handle(text[UiHostCalls.Prefix.Length..], Storage, message => GD.PushError($"GdomUi: {message}"));
			if (answer is not null)
				_backend?.EvaluateJavaScript($"window.__gdomSettle({answer})");
			return;
		}
		if (_messageReceived is null)
			_pendingIncoming.Add(text);
		else
			_messageReceived(text);
	}

	/// <summary>
	/// Delivers page messages kept while nobody was listening.
	/// </summary>
	private void FlushIncoming()
	{
		if (_messageReceived is null || _pendingIncoming.Count == 0)
			return;
		var pending = _pendingIncoming.ToArray();
		_pendingIncoming.Clear();
		foreach (var text in pending)
			_messageReceived?.Invoke(text);
	}

	/// <summary>
	/// Marks the page ready, flushes queued messages, applies the visibility request and raises
	/// <see cref="PageReady"/>. A ready signal from the page being replaced by <see cref="Navigate"/> is ignored.
	/// </summary>
	private void OnPageReady()
	{
		_documentReady = true;
		if (_backend is null || _awaitingNavigation)
			return;
		IsPageReady = true;
		_hasShownPage = true;
		foreach (var script in _queuedScripts)
			_backend.EvaluateJavaScript(script);
		_queuedScripts.Clear();
		ApplyVisibility();
		PageReady?.Invoke();
	}

	/// <summary>
	/// Queues messages from now on, because a new document is loading, whoever started the navigation.
	/// </summary>
	private void OnNavigationStarted()
	{
		_awaitingNavigation = false;
		IsPageReady = false;
	}

	/// <summary>
	/// Returns to the previous document when a navigation fails before replacing it.
	/// </summary>
	private void OnNavigationFailed()
	{
		_awaitingNavigation = false;
		if (_documentReady)
			OnPageReady();
	}

	/// <summary>
	/// Reloads the page after its process died, queuing messages until it is back.
	/// </summary>
	private void OnContentProcessTerminated()
	{
		GD.PushWarning("GdomUi: the page's process stopped; reloading it.");
		IsPageReady = false;
		_documentReady = false;
		_backend?.Reload();
	}

	/// <summary>
	/// Prints a forwarded console entry to Godot's output.
	/// </summary>
	/// <param name="json">The raw entry with <c>level</c> and <c>message</c>.</param>
	private static void HandleConsole(string json)
	{
		try
		{
			using var document = JsonDocument.Parse(json);
			var level = document.RootElement.GetProperty("level").GetString();
			var text = $"[web] {document.RootElement.GetProperty("message").GetString()}";
			switch (level)
			{
				case "error":
					GD.PushError(text);
					break;
				case "warn":
					GD.PushWarning(text);
					break;
				default:
					GD.Print(text);
					break;
			}
		}
		catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
		{
			GD.Print($"[web] {json}");
		}
	}

	/// <summary>
	/// Maps the path of an <c>app://ui/</c> URL to a file in a mounted folder or under <see cref="ContentRoot"/>.
	/// </summary>
	/// <remarks>
	/// A path whose first segment is a mounted prefix is answered from that folder alone, without falling back
	/// to <see cref="ContentRoot"/> or <see cref="StartPage"/>.
	/// </remarks>
	/// <param name="urlPath">The decoded URL path, starting with <c>/</c>.</param>
	/// <returns>The file, or a 404 response.</returns>
	private WebContent ResolveContent(string urlPath)
	{
		var relative = urlPath.Replace('\\', '/').TrimStart('/');
		var startFile = StartPage.Split('?', '#')[0].TrimStart('/');
		if (relative.Length == 0)
			relative = startFile;
		if (relative.Split('/').Any(segment => segment == ".."))
			return NotFound(urlPath, ContentRoot);

		var slash = relative.IndexOf('/');
		if (_mounts.TryGetValue(slash < 0 ? relative : relative[..slash], out var folder))
			return (TryReadMounted(folder, slash < 0 ? "" : relative[(slash + 1)..]) ?? NotFound(urlPath, folder)) with { CrossOrigin = false };

		return TryRead(relative)
			?? (Path.HasExtension(relative) ? null : TryRead(startFile))
			?? NotFound(urlPath, ContentRoot);
	}

	/// <summary>
	/// Reads a file under <see cref="ContentRoot"/> from the project, or from the assembly in exported games.
	/// </summary>
	/// <param name="relative">The path relative to the content root.</param>
	/// <returns>The file, or <see langword="null"/> when it is missing or outside the content root.</returns>
	private WebContent? TryRead(string relative)
	{
		var root = ContentRoot.SimplifyPath();
		var rootPrefix = root.EndsWith('/') ? root : root + "/";
		var path = root.PathJoin(relative).SimplifyPath();
		if (!path.StartsWith(rootPrefix, StringComparison.Ordinal))
			return null;

		if (Godot.FileAccess.FileExists(path))
			return new WebContent(200, MimeTypes.For(path), Godot.FileAccess.GetFileAsBytes(path));

		using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(EmbeddedResourcePrefix + path);
		if (stream is null)
			return null;
		using var buffer = new MemoryStream();
		stream.CopyTo(buffer);
		return new WebContent(200, MimeTypes.For(path), buffer.ToArray());
	}

	/// <summary>
	/// Reads a file from a mounted folder on disk.
	/// </summary>
	/// <param name="folder">The mounted folder.</param>
	/// <param name="relative">The path relative to the folder.</param>
	/// <returns>
	/// The file, a 500 response when it exists and could not be read, or <see langword="null"/> when it is
	/// missing, outside the folder or reached through a link.
	/// </returns>
	private static WebContent? TryReadMounted(string folder, string relative)
	{
		var root = folder.SimplifyPath();
		var rootPrefix = root.EndsWith('/') ? root : root + "/";
		var path = root.PathJoin(relative).SimplifyPath();
		if (!path.StartsWith(rootPrefix, StringComparison.Ordinal) || HasLinkBelow(root, path[rootPrefix.Length..]))
			return null;
		if (!Godot.FileAccess.FileExists(path))
			return null;

		using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
		var error = file is null ? Godot.FileAccess.GetOpenError() : Error.Ok;
		byte[] body = [];
		if (file is not null)
		{
			body = file.GetBuffer((long)file.GetLength());
			error = file.GetError();
		}
		if (error is Error.Ok)
			return new WebContent(200, MimeTypes.For(path), body);

		GD.PushWarning($"GdomUi: could not read {path}: {error}.");
		return new WebContent(500, "text/plain; charset=utf-8", System.Text.Encoding.UTF8.GetBytes($"Could not read: {relative}"));
	}

	/// <summary>
	/// Checks whether a path inside a mounted folder goes through a symbolic link or a junction, which could
	/// lead out of the folder. The folder itself may be a link.
	/// </summary>
	/// <param name="root">The mounted folder.</param>
	/// <param name="relative">The simplified path below the folder.</param>
	/// <returns><see langword="true"/> when the file or a folder on the way to it is a link.</returns>
	private static bool HasLinkBelow(string root, string relative)
	{
		var current = ProjectSettings.GlobalizePath(root);
		foreach (var segment in relative.Split('/', StringSplitOptions.RemoveEmptyEntries))
		{
			current = current.PathJoin(segment);
			try
			{
				if (new FileInfo(current).LinkTarget is not null)
					return true;
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// Builds a 404 response and reports the missing file.
	/// </summary>
	/// <param name="urlPath">The requested path.</param>
	/// <param name="folder">The folder the file was looked up in.</param>
	/// <returns>The response.</returns>
	private static WebContent NotFound(string urlPath, string folder)
	{
		GD.PushWarning($"GdomUi: {urlPath} not found in {folder}.");
		return new WebContent(404, "text/plain; charset=utf-8", System.Text.Encoding.UTF8.GetBytes($"Not found: {urlPath}"));
	}

	/// <summary>
	/// Checks whether loading a URL only changes the fragment of the current document.
	/// </summary>
	/// <param name="url">The URL to load.</param>
	/// <param name="currentUrl">The URL of the current document.</param>
	/// <returns><see langword="true"/> when both match up to a fragment that <paramref name="url"/> has.</returns>
	private static bool IsSameDocument(string url, string currentUrl)
	{
		var hash = url.IndexOf('#');
		if (hash < 0 || currentUrl.Length == 0)
			return false;
		var currentHash = currentUrl.IndexOf('#');
		var currentBase = currentHash < 0 ? currentUrl : currentUrl[..currentHash];
		return string.Equals(url[..hash], currentBase, StringComparison.Ordinal);
	}

	/// <summary>
	/// Reads the bridge script embedded in the assembly.
	/// </summary>
	/// <returns>The script source.</returns>
	/// <exception cref="InvalidOperationException">The script is not embedded.</exception>
	private static string LoadBridgeScript()
	{
		using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BridgeResourceName)
			?? throw new InvalidOperationException($"Embedded resource '{BridgeResourceName}' is missing.");
		using var reader = new StreamReader(stream);
		return reader.ReadToEnd();
	}
}
