using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gdom;

/// <summary>
/// The JSON shape of every message exchanged with the page.
/// </summary>
/// <param name="Type">Dotted message name, such as <c>app.info</c>, or <c>reply</c> for an answer to a request.</param>
/// <param name="Payload">Message data, if any.</param>
/// <param name="Id">Set on requests that expect a reply, and echoed on that reply.</param>
/// <param name="Error">Set on a reply when the request failed: the text to show.</param>
/// <param name="Code">Set on a reply when the request failed: the machine-readable reason.</param>
public sealed record UiEnvelope(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("payload")] JsonElement? Payload = null,
    [property: JsonPropertyName("id")] string? Id = null,
    [property: JsonPropertyName("error")] string? Error = null,
    [property: JsonPropertyName("code")] string? Code = null);
