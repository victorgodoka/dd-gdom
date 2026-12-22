using System;
using System.Collections.Generic;
using System.Text.Json;

namespace GodotWebUi.Tests;

/// <summary>
/// An <see cref="IUiHost"/> that records what the game posts and lets tests play the page.
/// </summary>
internal sealed class FakeUiHost : IUiHost
{
    /// <inheritdoc />
    public event Action<string>? MessageReceived;

    /// <summary>
    /// Gets every message posted to the page, parsed.
    /// </summary>
    public List<UiEnvelope> Posted { get; } = [];

    /// <inheritdoc />
    public void Post(string json) => Posted.Add(JsonSerializer.Deserialize<UiEnvelope>(json, UiRouter.Json)!);

    /// <inheritdoc />
    public void SetVisible(bool visible)
    {
    }

    /// <summary>
    /// Sends a message as if the page had sent it.
    /// </summary>
    /// <param name="json">The raw message.</param>
    public void FromPage(string json) => MessageReceived?.Invoke(json);
}
