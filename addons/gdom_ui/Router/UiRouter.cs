using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Gdom;

/// <summary>
/// Dispatches messages from the page to the handler registered for their type, and sends replies and events back.
/// </summary>
/// <remarks>
/// A message carrying an <c>id</c> is a request: its handler's return value, or its <see cref="UiError"/>, is sent back
/// as a <c>reply</c> with the same id. A failed reply carries the error text and a machine-readable code.
/// Messages without an id get no reply.
/// </remarks>
public sealed class UiRouter
{
    /// <summary>
    /// Serializer settings shared by both directions: camelCase names, nulls omitted.
    /// </summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// The connection to the page.
    /// </summary>
    private readonly IUiHost _host;

    /// <summary>
    /// Handlers by message type. Each takes the payload and returns the reply.
    /// </summary>
    private readonly Dictionary<string, Func<JsonElement?, object?>> _handlers = new(StringComparer.Ordinal);

    /// <summary>
    /// Creates a router and starts listening to <paramref name="host"/>.
    /// </summary>
    /// <param name="host">The page connection.</param>
    public UiRouter(IUiHost host)
    {
        _host = host;
        _host.MessageReceived += Handle;
    }

    /// <summary>
    /// Raised when a message cannot be parsed, has no handler, or its handler throws something other than <see cref="UiError"/>.
    /// </summary>
    public event Action<string>? Diagnostic;

    /// <summary>
    /// Gets the message types that have a handler.
    /// </summary>
    public IReadOnlyCollection<string> Types => _handlers.Keys;

    /// <summary>
    /// Registers a handler whose payload is deserialized to <typeparamref name="TPayload"/>.
    /// </summary>
    /// <typeparam name="TPayload">The payload type.</typeparam>
    /// <param name="type">The message type it answers.</param>
    /// <param name="handler">Returns the reply payload, or <see langword="null"/> for none.</param>
    /// <exception cref="ArgumentException">A handler is already registered for <paramref name="type"/>.</exception>
    public void On<TPayload>(string type, Func<TPayload, object?> handler)
    {
        _handlers.Add(type, payload =>
        {
            var value = payload is { } element ? element.Deserialize<TPayload>(Json) : default;
            if (value is null)
                throw new UiError($"'{type}' requires a payload.", UiError.PayloadRequired);
            return handler(value);
        });
    }

    /// <summary>
    /// Registers a handler for a message that carries no payload.
    /// </summary>
    /// <param name="type">The message type it answers.</param>
    /// <param name="handler">Returns the reply payload, or <see langword="null"/> for none.</param>
    /// <exception cref="ArgumentException">A handler is already registered for <paramref name="type"/>.</exception>
    public void On(string type, Func<object?> handler) => _handlers.Add(type, _ => handler());

    /// <summary>
    /// Sends an event the page did not ask for.
    /// </summary>
    /// <param name="type">The event type.</param>
    /// <param name="payload">The event data, if any.</param>
    public void Emit(string type, object? payload = null) => Send(new UiEnvelope(type, ToElement(payload)));

    /// <summary>
    /// Parses and dispatches one raw message from the page.
    /// </summary>
    /// <param name="json">The raw message.</param>
    public void Handle(string json)
    {
        UiEnvelope? message;
        try
        {
            message = JsonSerializer.Deserialize<UiEnvelope>(json, Json);
        }
        catch (JsonException ex)
        {
            Diagnostic?.Invoke($"Unreadable message: {ex.Message}");
            return;
        }

        if (message is null || string.IsNullOrEmpty(message.Type))
        {
            Diagnostic?.Invoke("Message without a type.");
            return;
        }

        if (!_handlers.TryGetValue(message.Type, out var handler))
        {
            Diagnostic?.Invoke($"No handler for '{message.Type}'.");
            Reply(message.Id, null, new UiError($"Unknown message '{message.Type}'.", UiError.UnknownMessage));
            return;
        }

        try
        {
            Reply(message.Id, handler(message.Payload), null);
        }
        catch (UiError ex)
        {
            Reply(message.Id, null, ex);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            Reply(message.Id, null, new UiError($"Invalid payload for '{message.Type}'.", UiError.InvalidPayload));
        }
        catch (Exception ex)
        {
            Diagnostic?.Invoke($"'{message.Type}' failed: {ex}");
            Reply(message.Id, null, new UiError("Internal error.", UiError.Internal));
        }
    }

    /// <summary>
    /// Sends the reply to a request; does nothing when the message was not a request.
    /// </summary>
    /// <param name="id">The request id, or <see langword="null"/>.</param>
    /// <param name="payload">The reply data.</param>
    /// <param name="error">The failure, when the request failed.</param>
    private void Reply(string? id, object? payload, UiError? error)
    {
        if (id is null)
            return;
        Send(new UiEnvelope("reply", error is null ? ToElement(payload) : null, id, error?.Message, error?.Code));
    }

    /// <summary>
    /// Serializes and posts a message to the page.
    /// </summary>
    /// <param name="envelope">The message.</param>
    private void Send(UiEnvelope envelope) => _host.Post(JsonSerializer.Serialize(envelope, Json));

    /// <summary>
    /// Converts a payload object to a JSON element.
    /// </summary>
    /// <param name="payload">The payload, or <see langword="null"/>.</param>
    /// <returns>The element, or <see langword="null"/> when there is no payload.</returns>
    private static JsonElement? ToElement(object? payload) =>
        payload is null ? null : JsonSerializer.SerializeToElement(payload, payload.GetType(), Json);
}
