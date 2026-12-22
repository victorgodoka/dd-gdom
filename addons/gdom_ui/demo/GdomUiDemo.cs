using System.Linq;
using System.Text.Json;
using Godot;

namespace Gdom.Demo;

/// <summary>
/// Demonstrates <see cref="GdomUi"/> and <see cref="UiRouter"/>: a Windows 7 style desktop made in HTML that
/// sends requests to the game, gets replies and events back, and hands the screen over to the game.
/// </summary>
/// <remarks>
/// Run the scene with <c>-- --gdom-selftest</c> to exercise the addon without input: the page reports what it
/// could fetch, store and get refused, confirms every message it gets, the view is hidden and shown again, and
/// the game quits. The page's source is <c>demo/src/app.ts</c>.
/// </remarks>
public partial class GdomUiDemo : Control
{
    /// <summary>
    /// The command-line argument that starts the self-test.
    /// </summary>
    private const string SelfTestArgument = "--gdom-selftest";

    /// <summary>
    /// The node that shows the page.
    /// </summary>
    private GdomUi _webUi = null!;

    /// <summary>
    /// The router for the page's requests.
    /// </summary>
    private UiRouter _router = null!;

    /// <summary>
    /// The label that shows the last message in the Godot scene.
    /// </summary>
    private Label _status = null!;

    /// <summary>
    /// Whether the self-test is running.
    /// </summary>
    private bool _selfTest;

    /// <summary>
    /// The text of a ping.
    /// </summary>
    /// <param name="Text">What the page typed.</param>
    private sealed record Ping(string Text);

    /// <summary>
    /// Switches the page to self-test mode before <see cref="GdomUi"/> loads it.
    /// </summary>
    public override void _EnterTree()
    {
        _selfTest = OS.GetCmdlineUserArgs().Contains(SelfTestArgument);
        if (_selfTest)
            GetNode<GdomUi>("GdomUi").StartPage = "index.html?selftest";
    }

    /// <summary>
    /// Registers the message handlers, wires the "back" button and starts the once-a-second event.
    /// </summary>
    /// <remarks>
    /// One message is posted before the page exists, to show that <see cref="GdomUi"/> keeps it until the page
    /// is ready. In self-test mode the router is created a second late, to check that <see cref="GdomUi"/>
    /// also keeps the page's messages until someone listens.
    /// </remarks>
    public override void _Ready()
    {
        _webUi = GetNode<GdomUi>("GdomUi");
        _status = GetNode<Label>("%Status");
        _webUi.PageReady += () => Log($"page ready, supported={_webUi.IsSupported}, visible={_webUi.IsUiVisible}");
        GetNode<Button>("%ShowButton").Pressed += _webUi.ShowUi;

        _webUi.Post(JsonSerializer.Serialize(new { type = "queued", payload = new { sentBeforeReady = true } }));

        if (_selfTest)
        {
            GetTree().CreateTimer(1.0).Timeout += Listen;
            return;
        }

        Listen();
        var timer = new Timer { WaitTime = 1.0, Autostart = true };
        timer.Timeout += () => _router.Emit("stats", new
        {
            fps = (int)Engine.GetFramesPerSecond(),
            memoryMb = (int)(OS.GetStaticMemoryUsage() >> 20),
        });
        AddChild(timer);
    }

    /// <summary>
    /// Creates the router over the web view and registers what the page may ask for.
    /// </summary>
    private void Listen()
    {
        _router = new UiRouter(_webUi);
        _router.Diagnostic += message => GD.PushWarning($"[demo] {message}");

        _router.On("system.info", () => new
        {
            engine = Engine.GetVersionInfo()["string"].AsString(),
            os = $"{OS.GetName()} {OS.GetVersion()}",
            renderer = RenderingServer.GetVideoAdapterName(),
        });
        _router.On<Ping>("ping", ping =>
        {
            Log($"page → ping: {ping.Text}");
            return new { echo = ping.Text, frame = Engine.GetFramesDrawn() };
        });
        _router.On("game.show", () =>
        {
            _webUi.HideUi();
            _status.Text = "The game is in front. The HTML is hidden.";
            return null;
        });

        _router.On<JsonElement>("selftest", results =>
        {
            Log($"page → selftest: {results.GetRawText()}");
            Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true });
            _router.Emit("echo", new { text = "Hello from Godot ✓" });
            return null;
        });
        _router.On<JsonElement>("received", message =>
        {
            var type = message.GetProperty("type").GetString();
            Log($"page → received: {type}");
            if (_selfTest)
                ContinueSelfTest(type);
            return null;
        });
    }

    /// <summary>
    /// Runs the next self-test step after the page confirmed the previous one.
    /// </summary>
    /// <param name="confirmed">The type of the message the page just received.</param>
    private void ContinueSelfTest(string? confirmed)
    {
        switch (confirmed)
        {
            case "echo":
                _webUi.Navigate("index.html?phase=2");
                _router.Emit("after_navigate");
                break;
            case "after_navigate":
                _webUi.EvaluateJavaScript("location.reload()");
                _router.Emit("after_reload");
                break;
            case "after_reload":
                _webUi.Navigate("index.html?phase=2#section");
                _router.Emit("after_fragment");
                break;
            case "after_fragment":
                _webUi.EvaluateJavaScript("location.href = 'ftp://example.invalid/'");
                _router.Emit("after_blocked");
                break;
            case "after_blocked":
                FinishSelfTest();
                break;
        }
    }

    /// <summary>
    /// Hides and shows the view again, takes the node out of the tree and puts it back, reports the states and
    /// quits.
    /// </summary>
    private async void FinishSelfTest()
    {
        _webUi.HideUi();
        Log($"hidden: visible={_webUi.IsUiVisible}");
        await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
        _webUi.ShowUi();
        Log($"shown: visible={_webUi.IsUiVisible}");
        await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);

        var parent = _webUi.GetParent();
        parent.RemoveChild(_webUi);
        _webUi.StartPage = "index.html?phase=3";
        var ready = new System.Threading.Tasks.TaskCompletionSource();
        _webUi.PageReady += ready.SetResult;
        parent.AddChild(_webUi);
        Log($"re-entered the tree: supported={_webUi.IsSupported}");
        if (_webUi.IsSupported)
            await ready.Task;
        Log("selftest done");
        GetTree().Quit();
    }

    /// <summary>
    /// Prints a line to the output and the on-screen status.
    /// </summary>
    /// <param name="text">The line.</param>
    private void Log(string text)
    {
        GD.Print($"[demo] {text}");
        _status.Text = text;
    }
}
