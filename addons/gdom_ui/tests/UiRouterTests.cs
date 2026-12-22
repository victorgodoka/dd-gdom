using System;
using System.Collections.Generic;
using Xunit;

namespace Gdom.Tests;

/// <summary>
/// Behaviour of <see cref="UiRouter"/>.
/// </summary>
public sealed class UiRouterTests
{
	/// <summary>
	/// The payload of the <c>save</c> request used by these tests.
	/// </summary>
	/// <param name="Name">What to save.</param>
	private sealed record Save(string Name);

	/// <summary>
	/// A request gets a reply with the same id and the handler's payload, in camelCase.
	/// </summary>
	[Fact]
	public void RequestGetsReplyWithSameId()
	{
		var host = new FakeUiHost();
		new UiRouter(host).On("app.info", () => new { Version = "1.0" });

		host.FromPage("""{"type":"app.info","id":"7"}""");

		var reply = Assert.Single(host.Posted);
		Assert.Equal("reply", reply.Type);
		Assert.Equal("7", reply.Id);
		Assert.Null(reply.Error);
		Assert.Equal("1.0", reply.Payload!.Value.GetProperty("version").GetString());
	}

	/// <summary>
	/// A typed handler gets its payload deserialized.
	/// </summary>
	[Fact]
	public void PayloadIsDeserialized()
	{
		var host = new FakeUiHost();
		new UiRouter(host).On<Save>("save", save => new { saved = save.Name });

		host.FromPage("""{"type":"save","id":"1","payload":{"name":"slot"}}""");

		Assert.Equal("slot", Assert.Single(host.Posted).Payload!.Value.GetProperty("saved").GetString());
	}

	/// <summary>
	/// A message without an id runs its handler but gets no reply.
	/// </summary>
	[Fact]
	public void MessageWithoutIdGetsNoReply()
	{
		var host = new FakeUiHost();
		var saved = new List<string>();
		new UiRouter(host).On<Save>("save", save =>
		{
			saved.Add(save.Name);
			return null;
		});

		host.FromPage("""{"type":"save","payload":{"name":"slot"}}""");

		Assert.Equal("slot", Assert.Single(saved));
		Assert.Empty(host.Posted);
	}

	/// <summary>
	/// A <see cref="UiError"/> becomes the reply error.
	/// </summary>
	[Fact]
	public void UiErrorBecomesReplyError()
	{
		var host = new FakeUiHost();
		new UiRouter(host).On<Save>("save", _ => throw new UiError("Choose a name first."));

		host.FromPage("""{"type":"save","id":"1","payload":{"name":" "}}""");

		var reply = Assert.Single(host.Posted);
		Assert.Equal("Choose a name first.", reply.Error);
		Assert.Equal(UiError.Rejected, reply.Code);
	}

	/// <summary>
	/// A <see cref="UiError"/> with an empty message still sends its text and code, so the page sees a failure.
	/// </summary>
	[Fact]
	public void EmptyUiErrorMessageIsStillSent()
	{
		var host = new FakeUiHost();
		new UiRouter(host).On("buy", () => throw new UiError(string.Empty, "sold_out"));

		host.FromPage("""{"type":"buy","id":"1"}""");

		var reply = Assert.Single(host.Posted);
		Assert.Equal(string.Empty, reply.Error);
		Assert.Equal("sold_out", reply.Code);
	}

	/// <summary>
	/// A page message with its own <c>code</c> field of another type is still handled.
	/// </summary>
	[Theory]
	[InlineData("500")]
	[InlineData("{\"a\":[1]}")]
	[InlineData("true")]
	public void ForeignCodeFieldIsIgnored(string code)
	{
		var host = new FakeUiHost();
		new UiRouter(host).On("report", () => "ok");

		host.FromPage($$"""{"type":"report","code":{{code}},"id":"4"}""");

		Assert.Null(Assert.Single(host.Posted).Error);
	}

	/// <summary>
	/// A <see cref="UiError"/> created with a code sends that code.
	/// </summary>
	[Fact]
	public void UiErrorCodeIsSent()
	{
		var host = new FakeUiHost();
		new UiRouter(host).On("buy", () => throw new UiError("Not enough gold.", "not_enough_gold"));

		host.FromPage("""{"type":"buy","id":"1"}""");

		Assert.Equal("not_enough_gold", Assert.Single(host.Posted).Code);
	}

	/// <summary>
	/// Any other exception is reported, and the page only learns that the request failed.
	/// </summary>
	[Fact]
	public void OtherExceptionsAreHiddenFromThePage()
	{
		var host = new FakeUiHost();
		var router = new UiRouter(host);
		var diagnostics = new List<string>();
		router.Diagnostic += diagnostics.Add;
		router.On("boom", () => throw new InvalidOperationException("secret"));

		host.FromPage("""{"type":"boom","id":"1"}""");

		Assert.Contains("secret", Assert.Single(diagnostics));
		var reply = Assert.Single(host.Posted);
		Assert.Equal("Internal error.", reply.Error);
		Assert.Equal(UiError.Internal, reply.Code);
	}

	/// <summary>
	/// An unknown type is reported and, when it is a request, answered with an error.
	/// </summary>
	[Fact]
	public void UnknownTypeIsReportedAndAnswered()
	{
		var host = new FakeUiHost();
		var router = new UiRouter(host);
		var diagnostics = new List<string>();
		router.Diagnostic += diagnostics.Add;

		host.FromPage("""{"type":"nope","id":"3"}""");

		Assert.Contains("nope", Assert.Single(diagnostics));
		var reply = Assert.Single(host.Posted);
		Assert.Equal("Unknown message 'nope'.", reply.Error);
		Assert.Equal(UiError.UnknownMessage, reply.Code);
	}

	/// <summary>
	/// Malformed JSON is reported and does not throw.
	/// </summary>
	[Fact]
	public void MalformedJsonIsReported()
	{
		var host = new FakeUiHost();
		var router = new UiRouter(host);
		var diagnostics = new List<string>();
		router.Diagnostic += diagnostics.Add;

		host.FromPage("{not json");

		Assert.Single(diagnostics);
		Assert.Empty(host.Posted);
	}

	/// <summary>
	/// A request with a missing or mistyped payload gets an error reply.
	/// </summary>
	[Theory]
	[InlineData("""{"type":"save","id":"2"}""", "'save' requires a payload.", UiError.PayloadRequired)]
	[InlineData("""{"type":"save","id":"2","payload":{"name":5}}""", "Invalid payload for 'save'.", UiError.InvalidPayload)]
	public void BadPayloadIsRejected(string json, string error, string code)
	{
		var host = new FakeUiHost();
		new UiRouter(host).On<Save>("save", save => save.Name);

		host.FromPage(json);

		var reply = Assert.Single(host.Posted);
		Assert.Equal(error, reply.Error);
		Assert.Equal(code, reply.Code);
	}

	/// <summary>
	/// Events are sent with their type and camelCase payload and no id.
	/// </summary>
	[Fact]
	public void EmitSendsEventWithoutId()
	{
		var host = new FakeUiHost();

		new UiRouter(host).Emit("level.finished", new { Won = true, Turns = 5 });

		var message = Assert.Single(host.Posted);
		Assert.Equal("level.finished", message.Type);
		Assert.Null(message.Id);
		Assert.True(message.Payload!.Value.GetProperty("won").GetBoolean());
		Assert.Equal(5, message.Payload!.Value.GetProperty("turns").GetInt32());
	}
}
