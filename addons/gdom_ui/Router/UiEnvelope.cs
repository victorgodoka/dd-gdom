using System;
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
    [property: JsonPropertyName("code"), JsonConverter(typeof(ReplyCodeConverter))] string? Code = null);

/// <summary>
/// Reads the <c>code</c> of a message without refusing the message when it is not a string.
/// </summary>
/// <remarks>
/// Only replies from the game carry a code. A page's own client may already use a field with that name for
/// something else, such as a number, and its messages must keep working.
/// </remarks>
internal sealed class ReplyCodeConverter : JsonConverter<string?>
{
    /// <summary>
    /// Reads a string, and skips anything else.
    /// </summary>
    /// <param name="reader">The reader, on the value.</param>
    /// <param name="typeToConvert">The target type.</param>
    /// <param name="options">The serializer options.</param>
    /// <returns>The string, or <see langword="null"/> for any other kind of value.</returns>
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return reader.GetString();
        reader.Skip();
        return null;
    }

    /// <summary>
    /// Writes the code as a string.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The code.</param>
    /// <param name="options">The serializer options.</param>
    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
