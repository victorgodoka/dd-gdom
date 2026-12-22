using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gdom;

/// <summary>
/// Answers the calls the injected bridge makes to the addon itself, such as <c>gdom.storage.get</c>.
/// </summary>
/// <remarks>
/// These calls travel on the same channel as the page's own messages, marked with <see cref="Prefix"/>, so the
/// native backends need no extra channel. <see cref="GdomUi"/> takes them out before raising
/// <see cref="GdomUi.MessageReceived"/>. Each call is a JSON object with <c>id</c>, <c>method</c> and
/// <c>params</c>; each answer has the same <c>id</c> and either <c>result</c> or <c>error</c>.
/// </remarks>
public static class UiHostCalls
{
    /// <summary>
    /// Marks a page message as a call to the addon. Must match <c>InternalPrefix</c> in <c>client/host.ts</c>.
    /// </summary>
    public const string Prefix = "\u001egdom:";

    /// <summary>
    /// The code of the error sent for a method the addon does not have.
    /// </summary>
    public const string UnknownMethod = "unknown_method";

    /// <summary>
    /// One call from the page.
    /// </summary>
    /// <param name="Id">Repeated on the answer.</param>
    /// <param name="Method">The method name, such as <c>storage.get</c>.</param>
    /// <param name="Params">The method's arguments.</param>
    private sealed record Call(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("method")] string? Method,
        [property: JsonPropertyName("params")] JsonElement? Params);

    /// <summary>
    /// Runs one call and builds its answer.
    /// </summary>
    /// <param name="json">The call, without <see cref="Prefix"/>.</param>
    /// <param name="storage">The storage the <c>storage.*</c> methods use.</param>
    /// <param name="report">Receives the failures the page does not see in full.</param>
    /// <returns>The answer as JSON, or <see langword="null"/> when the call cannot be answered.</returns>
    public static string? Handle(string json, UiStorage storage, Action<string>? report = null)
    {
        Call? call;
        try
        {
            call = JsonSerializer.Deserialize<Call>(json);
        }
        catch (JsonException exception)
        {
            report?.Invoke($"Unreadable host call: {exception.Message}");
            return null;
        }

        if (call?.Id is not { } id)
        {
            report?.Invoke("Host call without an id.");
            return null;
        }

        try
        {
            object? result = call.Method switch
            {
                "storage.get" => storage.GetJson(Text(call.Params, "key", UiStorage.InvalidKey)),
                "storage.set" => Set(storage, call.Params),
                "storage.delete" => storage.Delete(Text(call.Params, "key", UiStorage.InvalidKey)),
                _ => throw new UiError($"Unknown method '{call.Method}'.", UnknownMethod),
            };
            return JsonSerializer.Serialize(new { id, result }, UiRouter.Json);
        }
        catch (UiError error)
        {
            return Failure(id, error);
        }
        catch (Exception exception)
        {
            report?.Invoke($"'{call.Method}' failed: {exception}");
            return Failure(id, new UiError("Internal error.", UiError.Internal));
        }
    }

    /// <summary>
    /// Runs <c>storage.set</c>.
    /// </summary>
    /// <param name="storage">The storage.</param>
    /// <param name="parameters">The call's arguments.</param>
    /// <returns><see langword="null"/>: the method returns nothing.</returns>
    private static object? Set(UiStorage storage, JsonElement? parameters)
    {
        storage.SetJson(Text(parameters, "key", UiStorage.InvalidKey), Text(parameters, "value", UiStorage.InvalidValue));
        return null;
    }

    /// <summary>
    /// Reads a string argument.
    /// </summary>
    /// <param name="parameters">The call's arguments.</param>
    /// <param name="name">The argument name.</param>
    /// <param name="code">The code of the error thrown when it is missing or not a string.</param>
    /// <returns>The argument.</returns>
    /// <exception cref="UiError">The argument is missing or not a string.</exception>
    private static string Text(JsonElement? parameters, string name, string code)
    {
        if (parameters is { ValueKind: JsonValueKind.Object } element
            && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String)
            return value.GetString()!;
        throw new UiError($"'{name}' must be a string.", code);
    }

    /// <summary>
    /// Builds the answer to a failed call.
    /// </summary>
    /// <param name="id">The call's id.</param>
    /// <param name="error">The failure.</param>
    /// <returns>The answer as JSON.</returns>
    private static string Failure(string id, UiError error) =>
        JsonSerializer.Serialize(new { id, error = new { code = error.Code, message = error.Message } }, UiRouter.Json);
}
