using System;

namespace Gdom;

/// <summary>
/// A failure the page is allowed to see: its message becomes the reply's <c>error</c> and its
/// <see cref="Code"/> becomes the reply's <c>code</c>.
/// </summary>
/// <param name="message">The text sent back to the page.</param>
/// <param name="code">The machine-readable reason the page can branch on.</param>
public sealed class UiError(string message, string code = UiError.Rejected) : Exception(message)
{
    /// <summary>
    /// The code of a <see cref="UiError"/> created without one.
    /// </summary>
    public const string Rejected = "request_rejected";

    /// <summary>
    /// The code sent when no handler is registered for a message type.
    /// </summary>
    public const string UnknownMessage = "unknown_message";

    /// <summary>
    /// The code sent when a payload cannot be deserialized to the handler's type.
    /// </summary>
    public const string InvalidPayload = "invalid_payload";

    /// <summary>
    /// The code sent when a typed handler receives no payload.
    /// </summary>
    public const string PayloadRequired = "payload_required";

    /// <summary>
    /// The code sent when a handler throws anything other than a <see cref="UiError"/>.
    /// </summary>
    public const string Internal = "internal_error";

    /// <summary>
    /// Gets the machine-readable reason the page can branch on.
    /// </summary>
    public string Code { get; } = code;
}
