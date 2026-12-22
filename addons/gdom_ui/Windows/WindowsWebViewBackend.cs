#if GODOT_WINDOWS
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Godot;
using Microsoft.Web.WebView2.Core;

namespace Gdom.Windows;

/// <summary>
/// A WebView2 control hosted as a child of the Godot window.
/// </summary>
/// <remarks>
/// WebView2 is created asynchronously, so calls made before it exists are remembered and applied once it does.
/// It raises its events on the thread that created it, which is Godot's main thread. The bridge's three
/// channels share WebView2's single message channel, as <c>channel</c>, a line break, then the text.
/// Needs the WebView2 Runtime, which ships with Windows 11 and current Windows 10. A game can also ship a
/// Fixed Version runtime in a <c>WebView2Runtime</c> folder next to its executable, which is then used instead
/// of the installed one.
/// </remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class WindowsWebViewBackend : IWebViewBackend
{
	/// <summary>
	/// The URL scheme served from Godot's file system.
	/// </summary>
	private const string Scheme = "app";

	/// <summary>
	/// The folder next to the executable where a game can ship a Fixed Version runtime.
	/// </summary>
	private const string FixedRuntimeFolderName = "WebView2Runtime";

	/// <summary>
	/// The window handle, bridge script and content resolver.
	/// </summary>
	private readonly WebViewBackendOptions _options;

	/// <summary>
	/// The Fixed Version runtime the game ships, or <see langword="null"/> to use the installed one.
	/// </summary>
	private readonly string? _runtimeFolder;

	/// <summary>
	/// Whether the loader folder was given to WebView2. Allowed once for the process.
	/// </summary>
	private static bool _loaderFolderSet;

	/// <summary>
	/// The WebView2 environment, once it is created.
	/// </summary>
	private CoreWebView2Environment? _environment;

	/// <summary>
	/// The WebView2 controller, once it is created.
	/// </summary>
	private CoreWebView2Controller? _controller;

	/// <summary>
	/// The address to load when the controller is ready.
	/// </summary>
	private string? _pendingUrl;

	/// <summary>
	/// The size asked for, applied when the controller is ready.
	/// </summary>
	private System.Drawing.Rectangle _bounds;

	/// <summary>
	/// The visibility asked for, applied when the controller is ready.
	/// </summary>
	private bool _visible;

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
	/// Checks that WebView2 can run, then starts creating the web view, hidden, inside the given window.
	/// </summary>
	/// <remarks>
	/// The check is done here, before the asynchronous creation, so a missing runtime fails at once and the node
	/// reports the platform as unsupported instead of waiting for a page that will never load. The loader folder
	/// is set once for the process: WebView2 refuses the call after the loader library is in memory, which would
	/// fail every node created after the first.
	/// </remarks>
	/// <param name="options">The window handle, bridge script and content resolver.</param>
	/// <exception cref="InvalidOperationException">The loader library or the WebView2 Runtime is missing.</exception>
	public WindowsWebViewBackend(WebViewBackendOptions options)
	{
		_options = options;

		var assemblyFolder = Path.GetDirectoryName(typeof(WindowsWebViewBackend).Assembly.Location);
		var architecture = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
		var loaderFolder = Path.Combine(string.IsNullOrEmpty(assemblyFolder) ? AppContext.BaseDirectory : assemblyFolder, "runtimes", $"win-{architecture}", "native");
		if (!File.Exists(Path.Combine(loaderFolder, "WebView2Loader.dll")))
			throw new InvalidOperationException($"WebView2Loader.dll is missing from {loaderFolder}. Rebuild the C# project and export again.");
		if (!_loaderFolderSet)
		{
			CoreWebView2Environment.SetLoaderDllFolderPath(loaderFolder);
			_loaderFolderSet = true;
		}

		var fixedRuntime = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? string.Empty, FixedRuntimeFolderName);
		_runtimeFolder = Directory.Exists(fixedRuntime) ? fixedRuntime : null;

		string? version;
		try
		{
			version = CoreWebView2Environment.GetAvailableBrowserVersionString(_runtimeFolder);
		}
		catch (WebView2RuntimeNotFoundException)
		{
			version = null;
		}
		if (string.IsNullOrEmpty(version))
			throw new InvalidOperationException("the WebView2 Runtime is not installed. Get it from https://developer.microsoft.com/microsoft-edge/webview2/, or ship a Fixed Version runtime in a WebView2Runtime folder next to the game's executable.");

		Initialize();
	}

	/// <inheritdoc/>
	public string CurrentUrl => _controller?.CoreWebView2.Source ?? _pendingUrl ?? string.Empty;

	/// <inheritdoc/>
	public void Load(string url)
	{
		if (_controller is null)
			_pendingUrl = url;
		else
			_controller.CoreWebView2.Navigate(url);
	}

	/// <inheritdoc/>
	public void Reload() => _controller?.CoreWebView2.Reload();

	/// <inheritdoc/>
	public void EvaluateJavaScript(string script) => _controller?.CoreWebView2.ExecuteScriptAsync(script);

	/// <inheritdoc/>
	public void SetVisible(bool visible)
	{
		_visible = visible;
		if (_controller is null)
			return;
		_controller.IsVisible = visible;
		if (visible)
			_controller.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
		else
			SetFocus((IntPtr)_options.WindowHandle);
	}

	/// <inheritdoc/>
	public void Resize(int width, int height)
	{
		_bounds = new System.Drawing.Rectangle(0, 0, width, height);
		if (_controller is not null)
			_controller.Bounds = _bounds;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_disposed = true;
		_controller?.Close();
		_controller = null;
	}

	/// <summary>
	/// Creates the WebView2 environment and control, wires their events and applies the calls made meanwhile.
	/// </summary>
	/// <remarks>
	/// The profile is kept under <c>user://webview2</c>: by default WebView2 keeps it next to the executable,
	/// which is read-only once the game is installed.
	/// </remarks>
	private async void Initialize()
	{
		try
		{
			var environmentOptions = new CoreWebView2EnvironmentOptions(
				customSchemeRegistrations: [new CoreWebView2CustomSchemeRegistration(Scheme) { TreatAsSecure = true, HasAuthorityComponent = true }]);
			var environment = await CoreWebView2Environment.CreateAsync(_runtimeFolder, ProjectSettings.GlobalizePath("user://webview2"), environmentOptions);
			var controller = await environment.CreateCoreWebView2ControllerAsync((IntPtr)_options.WindowHandle);
			if (_disposed)
			{
				controller.Close();
				return;
			}

			controller.IsVisible = false;
			controller.Bounds = _bounds;
			if (_options.TransparentBackground)
				controller.DefaultBackgroundColor = System.Drawing.Color.Transparent;

			var view = controller.CoreWebView2;
			view.Settings.AreDevToolsEnabled = _options.DeveloperTools;
			view.Settings.AreDefaultContextMenusEnabled = _options.DeveloperTools;
			view.Settings.IsStatusBarEnabled = false;
			await view.AddScriptToExecuteOnDocumentCreatedAsync(_options.BridgeScript);

			view.AddWebResourceRequestedFilter($"{Scheme}://*", CoreWebView2WebResourceContext.All);
			view.WebResourceRequested += (_, e) => e.Response = Serve(environment, e.Request.Uri);
			view.WebMessageReceived += (_, e) => OnWebMessage(e);
			view.NavigationStarting += (_, e) => OnNavigationStarting(view, e);
			view.ContentLoading += (_, _) => NavigationCommitted?.Invoke();
			view.NavigationCompleted += (_, e) =>
			{
				if (!e.IsSuccess)
					NavigationFailed?.Invoke();
			};
			view.NewWindowRequested += (_, e) =>
			{
				e.Handled = true;
				OpenExternally(e.Uri);
			};
			view.ProcessFailed += (_, e) =>
			{
				if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.RenderProcessExited or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
					ContentProcessTerminated?.Invoke();
			};

			_environment = environment;
			_controller = controller;
			if (_pendingUrl is { } url)
				view.Navigate(url);
			_pendingUrl = null;
			if (_visible)
				SetVisible(true);
		}
		catch (WebView2RuntimeNotFoundException)
		{
			GD.PushError("GdomUi: the WebView2 Runtime is not installed. Get it from https://developer.microsoft.com/microsoft-edge/webview2/.");
		}
		catch (Exception exception)
		{
			GD.PushError($"GdomUi: could not create the web view: {exception}");
		}
	}

	/// <summary>
	/// Answers a request for an <c>app://</c> URL from the content resolver.
	/// </summary>
	/// <param name="environment">The environment that builds responses.</param>
	/// <param name="uri">The requested URL.</param>
	/// <returns>The response.</returns>
	private CoreWebView2WebResourceResponse Serve(CoreWebView2Environment environment, string uri)
	{
		WebContent content;
		try
		{
			content = _options.ResolveContent(Uri.UnescapeDataString(new Uri(uri).AbsolutePath));
		}
		catch (Exception exception)
		{
			GD.PushError($"GdomUi: failed to serve {uri}: {exception}");
			content = new WebContent(500, "text/plain; charset=utf-8", "Internal error"u8.ToArray());
		}

		var headers = $"Content-Type: {content.MimeType ?? "application/octet-stream"}\r\nCache-Control: no-store{(content.CrossOrigin ? "\r\nAccess-Control-Allow-Origin: *" : "")}";
		var reason = content.Status switch { 200 => "OK", 404 => "Not Found", _ => "Error" };
		return environment.CreateWebResourceResponse(new MemoryStream(content.Body ?? []), content.Status, reason, headers);
	}

	/// <summary>
	/// Raises the event of the bridge channel a page message was sent on.
	/// </summary>
	/// <param name="e">The message from the page.</param>
	private void OnWebMessage(CoreWebView2WebMessageReceivedEventArgs e)
	{
		if (!e.Source.StartsWith($"{Scheme}://", StringComparison.Ordinal))
			return;
		string text;
		try
		{
			text = e.TryGetWebMessageAsString();
		}
		catch (ArgumentException)
		{
			return;
		}

		var split = text.IndexOf('\n');
		if (split < 0)
			return;
		var body = text[(split + 1)..];
		switch (text[..split])
		{
			case "godot":
				MessageReceived?.Invoke(body);
				break;
			case "godotConsole":
				ConsoleReceived?.Invoke(body);
				break;
			case "godotReady":
				PageReady?.Invoke();
				break;
		}
	}

	/// <summary>
	/// Keeps the view on <c>app://</c>, sends web links to the system browser and reports new documents.
	/// </summary>
	/// <remarks>
	/// A change of fragment alone stays in the same document, so no ready signal will follow it and no new
	/// document is reported.
	/// </remarks>
	/// <param name="view">The web view.</param>
	/// <param name="e">The navigation about to start.</param>
	private void OnNavigationStarting(CoreWebView2 view, CoreWebView2NavigationStartingEventArgs e)
	{
		var scheme = e.Uri.Split(':')[0].ToLowerInvariant();
		if (scheme is not (Scheme or "about"))
		{
			e.Cancel = true;
			OpenExternally(e.Uri);
			return;
		}

		var target = e.Uri.Split('#');
		var current = view.Source.Split('#');
		var fragmentOnly = target.Length > 1 && target[0] == current[0] && target[1] != (current.Length > 1 ? current[1] : "");
		if (!fragmentOnly)
			NavigationStarted?.Invoke();
	}

	/// <summary>
	/// Opens a web or mail link in the system's default application; other schemes are ignored.
	/// </summary>
	/// <param name="uri">The link.</param>
	private static void OpenExternally(string uri)
	{
		if (uri.Split(':')[0].ToLowerInvariant() is "http" or "https" or "mailto")
			OS.ShellOpen(uri);
	}

	/// <summary>
	/// The Win32 function that gives a window the keyboard focus.
	/// </summary>
	[LibraryImport("user32.dll")]
	private static partial IntPtr SetFocus(IntPtr window);
}
#endif
