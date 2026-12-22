using System;

namespace GodotWebUi;

/// <summary>
/// The surface that shows the HTML navigation and carries raw messages to and from it.
/// Implemented by <see cref="WebUi"/>; tests can pass a fake to <see cref="UiRouter"/> instead.
/// </summary>
public interface IUiHost
{
    /// <summary>
    /// Raised for every raw JSON message the page sends.
    /// </summary>
    event Action<string>? MessageReceived;

    /// <summary>
    /// Sends a raw JSON message to the page.
    /// </summary>
    /// <param name="json">A serialized <see cref="UiEnvelope"/>.</param>
    void Post(string json);

    /// <summary>
    /// Shows or hides the HTML surface.
    /// </summary>
    /// <param name="visible"><see langword="true"/> to show it over the game.</param>
    void SetVisible(bool visible);
}
