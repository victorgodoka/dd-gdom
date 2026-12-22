using System;

namespace Gdom;

/// <summary>
/// A file served to the page through the <c>app://</c> scheme.
/// </summary>
/// <param name="Status">The HTTP status code.</param>
/// <param name="MimeType">The <c>Content-Type</c> of the body.</param>
/// <param name="Body">The response body.</param>
/// <param name="CrossOrigin">
/// Whether pages of other origins, such as a web page in an iframe, may read the response. Off for mounted
/// folders, which can hold the player's data.
/// </param>
internal readonly record struct WebContent(int Status, string MimeType, byte[] Body, bool CrossOrigin = true);

/// <summary>
/// Settings a platform backend needs to create its native web view.
/// </summary>
/// <param name="WindowHandle">The native handle of the Godot window to attach to.</param>
/// <param name="BridgeScript">JavaScript injected at document start of every page.</param>
/// <param name="ResolveContent">Maps the path of an <c>app://</c> URL to the content to serve.</param>
/// <param name="TransparentBackground">Whether the page background lets the game show through.</param>
/// <param name="DeveloperTools">Whether the web inspector is available.</param>
internal sealed record WebViewBackendOptions(
    long WindowHandle,
    string BridgeScript,
    Func<string, WebContent> ResolveContent,
    bool TransparentBackground,
    bool DeveloperTools);

/// <summary>
/// A native web view laid over the Godot window. Implemented once per platform.
/// </summary>
internal interface IWebViewBackend : IDisposable
{
    /// <summary>
    /// Raised with the raw string a page passed to <c>window.godotHost.post</c>.
    /// </summary>
    event Action<string>? MessageReceived;

    /// <summary>
    /// Raised with the raw JSON string of a console entry forwarded by the bridge.
    /// </summary>
    event Action<string>? ConsoleReceived;

    /// <summary>
    /// Raised when a page has loaded and its bridge is installed.
    /// </summary>
    event Action? PageReady;

    /// <summary>
    /// Raised when the main frame starts loading a new document, whoever started it.
    /// </summary>
    event Action? NavigationStarted;

    /// <summary>
    /// Raised when the new document replaces the previous one.
    /// </summary>
    event Action? NavigationCommitted;

    /// <summary>
    /// Raised when a started navigation fails before committing, leaving the previous document in place.
    /// </summary>
    event Action? NavigationFailed;

    /// <summary>
    /// Raised when the process rendering the page has crashed or been killed.
    /// </summary>
    event Action? ContentProcessTerminated;

    /// <summary>
    /// Gets the URL of the current document, or an empty string before the first load.
    /// </summary>
    string CurrentUrl { get; }

    /// <summary>
    /// Reloads the current document.
    /// </summary>
    void Reload();

    /// <summary>
    /// Navigates to a URL.
    /// </summary>
    /// <param name="url">An absolute URL, usually under <c>app://ui/</c>.</param>
    void Load(string url);

    /// <summary>
    /// Runs JavaScript in the current page without waiting for a result.
    /// </summary>
    /// <param name="script">The script source.</param>
    void EvaluateJavaScript(string script);

    /// <summary>
    /// Shows or hides the view, moving keyboard focus to it or back to the game.
    /// </summary>
    /// <param name="visible">Whether the view is shown.</param>
    void SetVisible(bool visible);

    /// <summary>
    /// Fits the view to the window's client area, on platforms where it does not follow the window by itself.
    /// </summary>
    /// <param name="width">The client width in pixels.</param>
    /// <param name="height">The client height in pixels.</param>
    void Resize(int width, int height);
}
