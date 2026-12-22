using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Gdom;

/// <summary>
/// Key-value storage kept in one JSON file. The page reaches it as <c>gdom.storage</c>, and the game through
/// <see cref="GdomUi.Storage"/>, so both read and write the same values.
/// </summary>
/// <remarks>
/// Every value is stored as JSON text. The whole file is read once and rewritten on each change, which suits
/// settings and save slots, not large or fast-changing data. A damaged file stops reads; the next write sets it
/// aside with a <c>.damaged</c> ending and starts again. Failures are thrown as <see cref="UiError"/> with
/// one of the codes declared here, so the page receives them as structured errors.
/// </remarks>
/// <param name="filePath">The absolute path of the JSON file. It is created on the first write.</param>
public sealed class UiStorage(string filePath)
{
    /// <summary>
    /// The code of the error thrown for a key that is null or empty.
    /// </summary>
    public const string InvalidKey = "invalid_key";

    /// <summary>
    /// The code of the error thrown for a value that is missing or cannot be converted to JSON.
    /// </summary>
    public const string InvalidValue = "invalid_value";

    /// <summary>
    /// The code of the error thrown when a stored value cannot be read as the requested type.
    /// </summary>
    public const string CorruptValue = "corrupt_value";

    /// <summary>
    /// The code of the error thrown when the file cannot be read or written.
    /// </summary>
    public const string Unavailable = "storage_unavailable";

    /// <summary>
    /// The values by key, as they are in the file. <see langword="null"/> until the file is read.
    /// </summary>
    private Dictionary<string, string>? _values;

    /// <summary>
    /// Gets the absolute path of the JSON file.
    /// </summary>
    public string FilePath { get; } = filePath;

    /// <summary>
    /// Gets the keys that have a value.
    /// </summary>
    /// <exception cref="UiError">The file cannot be read.</exception>
    public IReadOnlyCollection<string> Keys => Load().Keys;

    /// <summary>
    /// Reads a value and converts it from JSON.
    /// </summary>
    /// <typeparam name="T">The type the value was saved with.</typeparam>
    /// <param name="key">The key.</param>
    /// <returns>The value, or the default of <typeparamref name="T"/> when the key does not exist.</returns>
    /// <exception cref="UiError">The key is invalid, the file cannot be read, or the value is not a <typeparamref name="T"/>.</exception>
    public T? Get<T>(string key)
    {
        var json = GetJson(key);
        if (json is null)
            return default;
        try
        {
            return JsonSerializer.Deserialize<T>(json, UiRouter.Json);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new UiError($"The value stored under '{key}' is not a valid {typeof(T).Name}.", CorruptValue);
        }
    }

    /// <summary>
    /// Converts a value to JSON and saves it.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="UiError">The key is invalid, the value cannot be converted, or the file cannot be written.</exception>
    public void Set<T>(string key, T value)
    {
        string json;
        try
        {
            json = JsonSerializer.Serialize(value, UiRouter.Json);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new UiError($"The value for '{key}' cannot be converted to JSON.", InvalidValue);
        }
        SetJson(key, json);
    }

    /// <summary>
    /// Reads a value as the JSON text it was saved as.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The JSON text, or <see langword="null"/> when the key does not exist.</returns>
    /// <exception cref="UiError">The key is invalid or the file cannot be read.</exception>
    public string? GetJson(string key)
    {
        CheckKey(key);
        return Load().GetValueOrDefault(key);
    }

    /// <summary>
    /// Saves a value that is already JSON text.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="json">The JSON text.</param>
    /// <exception cref="UiError">The key is invalid, the text is missing, or the file cannot be written.</exception>
    public void SetJson(string key, string json)
    {
        CheckKey(key);
        if (json is null)
            throw new UiError($"The value for '{key}' is missing.", InvalidValue);
        Save(new Dictionary<string, string>(Load(recover: true)) { [key] = json });
    }

    /// <summary>
    /// Removes a value.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when the key existed.</returns>
    /// <exception cref="UiError">The key is invalid or the file cannot be written.</exception>
    public bool Delete(string key)
    {
        CheckKey(key);
        var values = new Dictionary<string, string>(Load(recover: true));
        if (!values.Remove(key))
            return false;
        Save(values);
        return true;
    }

    /// <summary>
    /// Refuses a key that is null or empty.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <exception cref="UiError">The key is null or empty.</exception>
    private static void CheckKey(string key)
    {
        if (string.IsNullOrEmpty(key))
            throw new UiError("A storage key must be a non-empty string.", InvalidKey);
    }

    /// <summary>
    /// Gets the values, reading the file the first time.
    /// </summary>
    /// <remarks>
    /// A file that is not valid JSON stops every read. A write must still be possible, or the storage would stay
    /// broken until someone deleted the file by hand, so with <paramref name="recover"/> the damaged file is
    /// renamed to end in <c>.damaged</c> and the storage starts empty.
    /// </remarks>
    /// <param name="recover">Whether to set a damaged file aside instead of failing.</param>
    /// <returns>The values by key.</returns>
    /// <exception cref="UiError">The file exists but cannot be read, or is damaged and was not set aside.</exception>
    private Dictionary<string, string> Load(bool recover = false)
    {
        if (_values is not null)
            return _values;
        try
        {
            return _values = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FilePath)) ?? new()
                : new();
        }
        catch (JsonException) when (recover)
        {
            try
            {
                File.Move(FilePath, FilePath + ".damaged", overwrite: true);
            }
            catch (Exception)
            {
                throw new UiError("The storage file is damaged and cannot be replaced.", Unavailable);
            }
            return _values = new();
        }
        catch (JsonException)
        {
            throw new UiError("The storage file is damaged.", Unavailable);
        }
        catch (Exception)
        {
            throw new UiError("The storage file cannot be read.", Unavailable);
        }
    }

    /// <summary>
    /// Writes every value to the file, then keeps them as the values in memory.
    /// </summary>
    /// <remarks>
    /// The data goes to a temporary file that is flushed to the disk and then renamed over the real file, so a
    /// crash or a power cut leaves either the old file or the new one. The values in memory change only after the
    /// write succeeds, so they always match the file.
    /// </remarks>
    /// <param name="values">The values by key.</param>
    /// <exception cref="UiError">The file cannot be written.</exception>
    private void Save(Dictionary<string, string> values)
    {
        if (string.IsNullOrWhiteSpace(FilePath))
            throw new UiError("The storage has no file path.", Unavailable);
        try
        {
            if (Path.GetDirectoryName(FilePath) is { Length: > 0 } folder)
                Directory.CreateDirectory(folder);
            var temporary = FilePath + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, values);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, FilePath, overwrite: true);
        }
        catch (Exception)
        {
            throw new UiError("The storage file cannot be written.", Unavailable);
        }
        _values = values;
    }
}
