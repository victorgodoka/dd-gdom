using System.Text.Json;
using System.Text.Json.Serialization;

namespace GodotWebUi;

/// <summary>
/// The JSON shape of every message exchanged with the page.
/// </summary>
/// <param name="Type">Dotted message name, such as <c>app.info</c>, or <c>reply</c> for an answer to a request.</param>
/// <param name="Payload">Message data, if any.</param>
/// <param name="Id">Set on requests that expect a reply, and echoed on that reply.</param>
/// <param name="Error">Set on a reply when the request failed.</param>
public sealed record UiEnvelope(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("payload")] JsonElement? Payload = null,
    [property: JsonPropertyName("id")] string? Id = null,
    [property: JsonPropertyName("error")] string? Error = null);
