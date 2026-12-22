using System;
using System.IO;
using System.Text.Json;
using Xunit;

namespace Gdom.Tests;

/// <summary>
/// Behaviour of <see cref="UiStorage"/> and of the calls the page makes to it through <see cref="UiHostCalls"/>.
/// </summary>
public sealed class UiStorageTests : IDisposable
{
	/// <summary>
	/// A folder of its own for each test.
	/// </summary>
	private readonly string _folder = Path.Combine(Path.GetTempPath(), "gdom-tests-" + Guid.NewGuid().ToString("N"));

	/// <summary>
	/// Gets the storage file used by a test. It does not exist until something is saved.
	/// </summary>
	private string FilePath => Path.Combine(_folder, "nested", "storage.json");

	/// <summary>
	/// A saved value.
	/// </summary>
	/// <param name="Volume">A number.</param>
	/// <param name="Name">A text.</param>
	private sealed record Settings(double Volume, string Name);

	/// <summary>
	/// Removes the files a test wrote.
	/// </summary>
	public void Dispose()
	{
		if (Directory.Exists(_folder))
			Directory.Delete(_folder, recursive: true);
	}

	/// <summary>
	/// A typed value comes back as it was saved, and is still there for a new instance on the same file.
	/// </summary>
	[Fact]
	public void ValueSurvivesANewInstance()
	{
		new UiStorage(FilePath).Set("settings", new Settings(0.8, "Olá ✓"));

		Assert.Equal(new Settings(0.8, "Olá ✓"), new UiStorage(FilePath).Get<Settings>("settings"));
	}

	/// <summary>
	/// A missing key reads as null and deleting it is not an error.
	/// </summary>
	[Fact]
	public void MissingKeyIsNull()
	{
		var storage = new UiStorage(FilePath);

		Assert.Null(storage.GetJson("nothing"));
		Assert.Null(storage.Get<Settings>("nothing"));
		Assert.False(storage.Delete("nothing"));
	}

	/// <summary>
	/// A deleted key is gone, also for a new instance.
	/// </summary>
	[Fact]
	public void DeleteRemovesTheValue()
	{
		var storage = new UiStorage(FilePath);
		storage.Set("a", 1);
		storage.Set("b", 2);

		Assert.True(storage.Delete("a"));

		Assert.Equal(["b"], new UiStorage(FilePath).Keys);
	}

	/// <summary>
	/// An empty key is refused with a structured error.
	/// </summary>
	[Fact]
	public void EmptyKeyIsRefused()
	{
		var error = Assert.Throws<UiError>(() => new UiStorage(FilePath).Set("", 1));

		Assert.Equal(UiStorage.InvalidKey, error.Code);
	}

	/// <summary>
	/// A value of another type is reported as corrupt instead of crashing.
	/// </summary>
	[Fact]
	public void WrongTypeIsCorrupt()
	{
		var storage = new UiStorage(FilePath);
		storage.Set("settings", "just text");

		Assert.Equal(UiStorage.CorruptValue, Assert.Throws<UiError>(() => storage.Get<Settings>("settings")).Code);
	}

	/// <summary>
	/// A damaged file is reported, and is not overwritten by the failed read.
	/// </summary>
	[Fact]
	public void DamagedFileIsReported()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
		File.WriteAllText(FilePath, "{not json");

		Assert.Equal(UiStorage.Unavailable, Assert.Throws<UiError>(() => new UiStorage(FilePath).GetJson("a")).Code);
		Assert.Equal("{not json", File.ReadAllText(FilePath));
	}

	/// <summary>
	/// A write replaces a damaged file, keeps a copy of it, and the storage works again.
	/// </summary>
	[Fact]
	public void WriteRecoversFromADamagedFile()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
		File.WriteAllText(FilePath, "{not json");
		var storage = new UiStorage(FilePath);
		Assert.Throws<UiError>(() => storage.GetJson("a"));

		storage.Set("a", 1);

		Assert.Equal(1, new UiStorage(FilePath).Get<int>("a"));
		Assert.Equal("{not json", File.ReadAllText(FilePath + ".damaged"));
	}

	/// <summary>
	/// A value that refers to itself is refused with a structured error.
	/// </summary>
	[Fact]
	public void CyclicValueIsInvalid()
	{
		var node = new Node();
		node.Next = node;

		Assert.Equal(UiStorage.InvalidValue, Assert.Throws<UiError>(() => new UiStorage(FilePath).Set("node", node)).Code);
	}

	/// <summary>
	/// A value that refers to other values of its type.
	/// </summary>
	private sealed class Node
	{
		/// <summary>
		/// Gets or sets the next value.
		/// </summary>
		public Node? Next { get; set; }
	}

	/// <summary>
	/// A write that fails is reported as a structured error and leaves nothing in memory.
	/// </summary>
	[Theory]
	[InlineData("")]
	[InlineData("\0bad")]
	public void FailedWriteKeepsNothing(string path)
	{
		var storage = new UiStorage(path);

		Assert.Equal(UiStorage.Unavailable, Assert.Throws<UiError>(() => storage.Set("a", 1)).Code);
		Assert.Empty(storage.Keys);
	}

	/// <summary>
	/// The page's set, get and delete calls work and are answered with the call's id.
	/// </summary>
	[Fact]
	public void PageCallsRoundTrip()
	{
		var storage = new UiStorage(FilePath);

		var set = Answer("""{"id":"1","method":"storage.set","params":{"key":"k","value":"{\"a\":1}"}}""", storage);
		var get = Answer("""{"id":"2","method":"storage.get","params":{"key":"k"}}""", storage);
		var delete = Answer("""{"id":"3","method":"storage.delete","params":{"key":"k"}}""", storage);
		var missing = Answer("""{"id":"4","method":"storage.get","params":{"key":"k"}}""", storage);

		Assert.Equal("1", set.GetProperty("id").GetString());
		Assert.False(set.TryGetProperty("error", out _));
		Assert.Equal("""{"a":1}""", get.GetProperty("result").GetString());
		Assert.True(delete.GetProperty("result").GetBoolean());
		Assert.False(missing.TryGetProperty("result", out _));
		Assert.False(missing.TryGetProperty("error", out _));
	}

	/// <summary>
	/// A bad call is answered with a structured error instead of throwing.
	/// </summary>
	[Theory]
	[InlineData("""{"id":"1","method":"storage.get","params":{"key":""}}""", UiStorage.InvalidKey)]
	[InlineData("""{"id":"1","method":"storage.get","params":{"key":5}}""", UiStorage.InvalidKey)]
	[InlineData("""{"id":"1","method":"storage.set","params":{"key":"k"}}""", UiStorage.InvalidValue)]
	[InlineData("""{"id":"1","method":"storage.nope","params":{}}""", UiHostCalls.UnknownMethod)]
	public void BadPageCallGetsStructuredError(string json, string code)
	{
		var error = Answer(json, new UiStorage(FilePath)).GetProperty("error");

		Assert.Equal(code, error.GetProperty("code").GetString());
		Assert.False(string.IsNullOrEmpty(error.GetProperty("message").GetString()));
	}

	/// <summary>
	/// A call that cannot be answered is reported and dropped.
	/// </summary>
	[Theory]
	[InlineData("{not json")]
	[InlineData("""{"method":"storage.get"}""")]
	public void UnanswerableCallIsReported(string json)
	{
		string? reported = null;

		Assert.Null(UiHostCalls.Handle(json, new UiStorage(FilePath), message => reported = message));
		Assert.NotNull(reported);
	}

	/// <summary>
	/// Runs a page call and parses its answer.
	/// </summary>
	/// <param name="json">The call.</param>
	/// <param name="storage">The storage it uses.</param>
	/// <returns>The answer.</returns>
	private static JsonElement Answer(string json, UiStorage storage) =>
		JsonDocument.Parse(UiHostCalls.Handle(json, storage)!).RootElement;
}
