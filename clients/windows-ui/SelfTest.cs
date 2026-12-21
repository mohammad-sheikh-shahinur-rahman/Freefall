using System.IO;
using Freefall.Ui.Engine;
using Freefall.Ui.Services;
using Freefall.Ui.ViewModels;

namespace Freefall.Ui;

/// <summary>
/// Runs with <c>Freefall.exe --self-test</c>: checks the pure decision logic
/// (output parsing, argument building, provider mapping, history formatting)
/// without opening a window or starting the engine. Exit code 0 when all pass.
/// </summary>
public static class SelfTest
{
    private static int _passed;
    private static readonly List<string> Failures = [];

    public static int Run()
    {
        _passed = 0;
        Failures.Clear();

        ParserTests();
        CommandIdTests();
        ArgumentTests();
        ExitCodeTests();
        ProviderTests();
        BrainHostTests();
        HistoryTests();
        FormatTests();

        Console.Out.WriteLine($"self-test: {_passed} passed, {Failures.Count} failed");
        foreach (var failure in Failures) Console.Out.WriteLine("FAIL " + failure);
        Console.Out.Flush();
        return Failures.Count == 0 ? 0 : 1;
    }

    private static void Check(string name, bool condition, string? detail = null)
    {
        if (condition) _passed++;
        else Failures.Add(detail is null ? name : $"{name}: {detail}");
    }

    private static void Equal<T>(string name, T expected, T actual) =>
        Check(name, EqualityComparer<T>.Default.Equals(expected, actual), $"expected <{expected}>, got <{actual}>");

    // ------------------------------------------------------------------ parser

    private static void ParserTests()
    {
        var session = EngineLineParser.Parse("session s_5d2f985b549c41b4a270f  with freefall/0.2");
        Equal("session kind", EngineLineKind.Session, session.Kind);
        Equal("session brain name", "freefall/0.2", session.Text);

        var session2 = EngineLineParser.Parse("session s_abc with freefall/0.2");
        Equal("session id", "s_abc", session2.Id);
        Equal("session brain", "freefall/0.2", session2.Text);

        var verified = EngineLineParser.Parse("brain verified: it is the brain this launch started");
        Equal("verified kind", EngineLineKind.Verified, verified.Kind);
        Equal("verified text", "it is the brain this launch started", verified.Text);

        var notVerified = EngineLineParser.Parse("brain not verified: this launch did not start the brain at ws://127.0.0.1:8765/v1/session");
        Equal("not verified kind", EngineLineKind.NotVerified, notVerified.Kind);
        Check("not verified keeps url", notVerified.Text.Contains("ws://127.0.0.1:8765/v1/session"));

        var hosted = EngineLineParser.Parse("hosted services: none, the brain's planner, safety check and speech-to-text stay on this computer");
        Equal("hosted kind", EngineLineKind.HostedServices, hosted.Kind);

        var check = EngineLineParser.Parse("connected, no screen sent (no --text: connection check only)");
        Equal("connection check kind", EngineLineKind.ConnectedCheck, check.Kind);

        var noFrame = EngineLineParser.Parse("first capture sent no frame");
        Equal("no frame kind", EngineLineKind.NoFrame, noFrame.Kind);

        var say = EngineLineParser.Parse("say: This is a dry run. I plan every click and key, and post nothing.");
        Equal("say kind", EngineLineKind.Say, say.Kind);
        Equal("say text", "This is a dry run. I plan every click and key, and post nothing.", say.Text);

        var okCmd = EngineLineParser.Parse("c_000000000001 ok=true ");
        Equal("cmd ok kind", EngineLineKind.CommandResult, okCmd.Kind);
        Equal("cmd ok id", "c_000000000001", okCmd.Id);
        Equal("cmd ok flag", true, okCmd.Ok);
        Equal("cmd ok empty text", "", okCmd.Text);

        var badCmd = EngineLineParser.Parse("c_00000000000a ok=false window not found");
        Equal("cmd fail kind", EngineLineKind.CommandResult, badCmd.Kind);
        Equal("cmd fail id", "c_00000000000a", badCmd.Id);
        Equal("cmd fail flag", false, badCmd.Ok);
        Equal("cmd fail text", "window not found", badCmd.Text);

        var stopped = EngineLineParser.Parse("stopped: Esc pressed twice");
        Equal("stopped kind", EngineLineKind.Stopped, stopped.Kind);
        Equal("stopped text", "Esc pressed twice", stopped.Text);

        var released = EngineLineParser.Parse("released: shift, ctrl");
        Equal("released kind", EngineLineKind.Released, released.Kind);
        Equal("released text", "shift, ctrl", released.Text);

        var capture = EngineLineParser.Parse("capture: frame 1 1280x720");
        Equal("capture kind", EngineLineKind.Capture, capture.Kind);
        Equal("capture text", "frame 1 1280x720", capture.Text);

        var log = EngineLineParser.Parse("log: brain said no");
        Equal("log kind", EngineLineKind.Log, log.Kind);

        var err = EngineLineParser.Parse("error: cannot reach the brain: connection refused", isStderr: true);
        Equal("error kind", EngineLineKind.Error, err.Kind);
        Equal("error text", "cannot reach the brain: connection refused", err.Text);

        var note = EngineLineParser.Parse("brain: python: C:\\Program Files\\Freefall\\brain\\python\\python.exe", isStderr: true);
        Equal("stderr note kind", EngineLineKind.Note, note.Kind);

        var stderrSay = EngineLineParser.Parse("say: not on stderr", isStderr: true);
        Equal("stderr line is never stdout", EngineLineKind.Note, stderrSay.Kind);

        var plain = EngineLineParser.Parse("something new from a newer engine");
        Equal("unknown line is info", EngineLineKind.Info, plain.Kind);

        var trailing = EngineLineParser.Parse("say: hi   ");
        Equal("trailing spaces are trimmed", "hi", trailing.Text);
    }

    private static void CommandIdTests()
    {
        // "c_1 ok=true " style ids must still parse (regex allows hex digits only).
        var shortId = EngineLineParser.Parse("c_1 ok=true ");
        Equal("short id kind", EngineLineKind.CommandResult, shortId.Kind);
        Equal("short id text", "c_1", shortId.Id);
        Check("nickname is not a command", EngineLineParser.Parse("c_xyz ok=true ").Kind == EngineLineKind.Info);
        Check("ok must be true or false", EngineLineParser.Parse("c_12 ok=yes ").Kind == EngineLineKind.Info);
    }

    // ------------------------------------------------------------------ arguments

    private static void ArgumentTests()
    {
        var check = new RunRequest { EnginePath = "x.exe", BrainUrl = "ws://127.0.0.1:8765/v1/session" };
        Check("connection check has no text", check.IsConnectionCheck);
        Equal("connection check args",
            "--brain ws://127.0.0.1:8765/v1/session",
            string.Join(" ", check.BuildArguments()));

        var fakeCheck = new RunRequest { EnginePath = "x.exe", BrainUrl = "ws://b", Fake = true };
        Equal("fake connection check args", "--fake --brain ws://b", string.Join(" ", fakeCheck.BuildArguments()));

        var dry = new RunRequest { EnginePath = "x.exe", BrainUrl = "ws://b", Text = "  do it  ", Seconds = 30, Yes = true };
        Equal("dry-run args",
            "--brain ws://b --text do it --mode dry-run --seconds 30 --yes",
            string.Join(" ", dry.BuildArguments()));

        var bg = new RunRequest { EnginePath = "x.exe", BrainUrl = "ws://b", Text = "t", Mode = "background", PrivateApp = "Notepad", Seconds = 45, Yes = true };
        Equal("background args",
            "--brain ws://b --text t --mode background --seconds 45 --private Notepad --yes",
            string.Join(" ", bg.BuildArguments()));

        var bgNoApp = new RunRequest { EnginePath = "x.exe", BrainUrl = "ws://b", Text = "t", Mode = "background", Seconds = 45 };
        Check("background without app has no --private", !bgNoApp.BuildArguments().Contains("--private"));

        var guide = new RunRequest { EnginePath = "x.exe", BrainUrl = "ws://b", Text = "t", Mode = "guide", PrivateApp = "Notepad", Seconds = 20 };
        Check("guide does not pass --private", !guide.BuildArguments().Contains("--private"));
        Check("no --yes unless asked", !guide.BuildArguments().Contains("--yes"));

        var fake = new RunRequest { EnginePath = "x.exe", BrainUrl = "ws://b", Text = "t", Fake = true, Seconds = 10 };
        Equal("fake args first", "--fake", fake.BuildArguments()[0]);
        Check("task is one argument", fake.BuildArguments().Contains("t"));

        Equal("dry-run scope", "Your full screen (display 1)", dry.ScopeSentence());
        Equal("background scope", "Only the windows of Notepad (Private mode)", bg.ScopeSentence());
        Equal("background scope without app", "Your full screen (display 1)", bgNoApp.ScopeSentence());
    }

    // ------------------------------------------------------------------ results

    private static void ExitCodeTests()
    {
        Check("ok result", new RunResult(0, false, null).Ok);
        Check("stopped is ok", new RunResult(0, false, null).Ok);
        Check("canceled is not ok", !new RunResult(0, true, null).Ok);
        Check("start error is not ok", !RunResult.Failed("x").Ok);

        Equal("canceled text", "Stopped by you.", new RunResult(0, true, null).FailureText());
        Check("exit 3 names another Freefall", new RunResult(3, false, null).FailureText().Contains("Another Freefall"));
        Check("exit 2 names the arguments", new RunResult(2, false, null).FailureText().Contains("refused the arguments"));
        Check("exit 4 names the start", new RunResult(4, false, null).FailureText().Contains("could not start"));
        Check("exit 1 points at the log", new RunResult(1, false, null).FailureText().Contains("log"));
        Equal("start error passes through", "The engine could not start: boom", RunResult.Failed("The engine could not start: boom").FailureText());
        Equal("unknown exit code", "The engine stopped with exit code 9.", new RunResult(9, false, null).FailureText());
    }

    // ------------------------------------------------------------------ providers

    private static void ProviderTests()
    {
        Equal("default vendor", "openrouter", ProviderEnvironment.VendorOf(null));
        Equal("default vendor for blank", "openrouter", ProviderEnvironment.VendorOf("   "));
        Equal("vendor of model", "openai", ProviderEnvironment.VendorOf("openai:gpt-6-luna"));
        Equal("vendor lowercased", "openrouter", ProviderEnvironment.VendorOf("OpenRouter:anthropic/claude-haiku-5.5"));
        Equal("vendor without model", "ollama", ProviderEnvironment.VendorOf("ollama"));

        Equal("openai key var", "OPENAI_API_KEY", ProviderEnvironment.KeyVariableFor("openai:gpt-6-luna"));
        Equal("anthropic key var", "ANTHROPIC_API_KEY", ProviderEnvironment.KeyVariableFor("anthropic:claude"));
        Equal("openrouter key var", "OPENROUTER_API_KEY", ProviderEnvironment.KeyVariableFor("openrouter:anthropic/claude-haiku-5.5"));
        Equal("openrouter default key var", "OPENROUTER_API_KEY", ProviderEnvironment.KeyVariableFor(""));
        Equal("deepseek key var", "DEEPSEEK_API_KEY", ProviderEnvironment.KeyVariableFor("deepseek:r1"));
        Equal("vercel key var", "AI_GATEWAY_API_KEY", ProviderEnvironment.KeyVariableFor("vercel:model"));
        Equal("dexter key var", "FREEFALL_DEXTER_KEY", ProviderEnvironment.KeyVariableFor("dexter:local"));
        Equal("fake takes no key", null, ProviderEnvironment.KeyVariableFor("fake:demo"));
        Equal("local takes no key", null, ProviderEnvironment.KeyVariableFor("local:demo"));
        Equal("unknown vendor takes no key", null, ProviderEnvironment.KeyVariableFor("mystery:model"));

        Check("fake is demo", ProviderEnvironment.IsDemo("fake:demo"));
        Check("fake prefix case-insensitive", ProviderEnvironment.IsDemo("FAKE:Demo"));
        Check("hosted is not demo", !ProviderEnvironment.IsDemo("openai:gpt-6-luna"));
        Check("needs key", ProviderEnvironment.NeedsKey("openai:gpt-6-luna"));
        Check("demo needs no key", !ProviderEnvironment.NeedsKey("fake:demo"));

        var demo = ProviderEnvironment.Build("fake:demo", "sk-should-not-be-used");
        Equal("demo provider env", "fake:demo", demo["FREEFALL_PROVIDER"]);
        Equal("demo decider stays local", "local", demo["FREEFALL_DECIDER"]);
        Check("demo passes no key variable", demo.Keys.All(k => !k.EndsWith("_API_KEY")));
        Check("stale owner token is removed", demo.ContainsKey("FREEFALL_OWNER_TOKEN") && demo["FREEFALL_OWNER_TOKEN"] is null);
        Check("stale owner brain is removed", demo.ContainsKey("FREEFALL_OWNER_BRAIN") && demo["FREEFALL_OWNER_BRAIN"] is null);

        var hosted = ProviderEnvironment.Build("openai:gpt-6-luna", "sk-test");
        Equal("hosted provider env", "openai:gpt-6-luna", hosted["FREEFALL_PROVIDER"]);
        Equal("hosted key goes to vendor var", "sk-test", hosted["OPENAI_API_KEY"]);
        Check("hosted does not force local decider", !hosted.ContainsKey("FREEFALL_DECIDER"));

        var noKey = ProviderEnvironment.Build("openai:gpt-6-luna", null);
        Check("empty key is not passed", !noKey.Keys.Any(k => k.EndsWith("_API_KEY")));

        var blank = ProviderEnvironment.Build("", null);
        Check("blank provider leaves the brain default", !blank.ContainsKey("FREEFALL_PROVIDER"));

        var fakeWithKey = ProviderEnvironment.Build("fake:demo", "sk-x");
        Check("fake never receives a key", !fakeWithKey.Keys.Any(k => k.EndsWith("_API_KEY")));

        var other = ProviderEnvironment.Build("deepseek:r1", "sk-d");
        Equal("key maps to the right vendor", "sk-d", other["DEEPSEEK_API_KEY"]);
    }

    // ------------------------------------------------------------------ brain host

    private static void BrainHostTests()
    {
        Equal("local target of the default url", ("127.0.0.1", 8765), BrainHost.LocalTargetOf("ws://127.0.0.1:8765/v1/session"));
        Equal("localhost binds loopback", ("127.0.0.1", 8765), BrainHost.LocalTargetOf("ws://localhost:8765/v1/session"));
        Equal("ipv6 loopback binds itself", ("::1", 8765), BrainHost.LocalTargetOf("ws://[::1]:8765/v1/session"));
        Equal("explicit port 80", ("127.0.0.1", 80), BrainHost.LocalTargetOf("ws://127.0.0.1/v1/session"));
        Equal("secure default port", ("127.0.0.1", 443), BrainHost.LocalTargetOf("wss://127.0.0.1/v1/session"));
        Check("remote host is not started locally", BrainHost.LocalTargetOf("ws://192.168.1.20:8765/v1/session") is null);
        Check("https is not a brain url", BrainHost.LocalTargetOf("https://127.0.0.1:8765") is null);
        Check("garbage is not a brain url", BrainHost.LocalTargetOf("not a url") is null);
        Check("other loopback addresses are left alone", BrainHost.LocalTargetOf("ws://127.0.0.2:8765/v1/session") is null);

        var token = BrainHost.NewOwnerToken();
        Equal("owner token length", 64, token.Length);
        Check("owner token is lowercase hex", token.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'));
        Check("owner tokens are fresh", token != BrainHost.NewOwnerToken());

        var root = Path.Combine(Path.GetTempPath(), "freefall-selftest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var bin = Path.Combine(root, "bin");
            var python = Path.Combine(root, "brain", "python", "python.exe");
            Directory.CreateDirectory(bin);
            Directory.CreateDirectory(Path.GetDirectoryName(python)!);
            File.WriteAllBytes(python, []);
            var engine = Path.Combine(bin, "freefall-windows.exe");
            Equal("bundled python sits one folder above bin", python, BrainHost.BundledPythonFor(engine));
            File.Delete(python);
            Check("no python means no bundled brain", BrainHost.BundledPythonFor(engine) is null);
            Check("no engine path means no bundled brain", BrainHost.BundledPythonFor(null) is null);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { /* best effort */ }
        }
    }

    // ------------------------------------------------------------------ history

    private static void HistoryTests()
    {
        var done = new HistoryVm(new HistoryEntry
        {
            Title = "Summarize this page",
            Mode = "dry-run",
            Status = "done",
            StartedUtc = DateTime.UtcNow.AddMinutes(-3),
            DurationMs = 4200,
            Answer = "The page is about tides.",
        });
        Equal("done kind", StepKind.Done, done.Kind);
        Equal("done mode label", "Dry-run", done.ModeLabel);
        Equal("done duration", "4.2 s", done.DurationText);
        Equal("done ago", "3 m", done.AgoText);
        Equal("done status label", "Done", done.StatusLabel);
        Equal("done detail is the answer", "The page is about tides.", done.Detail);
        Check("done has detail", done.HasDetail);
        Check("done subtitle has mode", done.Subtitle.Contains("Dry-run"));

        var stopped = new HistoryVm(new HistoryEntry { Title = "T", Mode = "background", Status = "stopped", DurationMs = 61_000, Answer = "half" });
        Equal("stopped kind", StepKind.Warn, stopped.Kind);
        Equal("stopped mode label", "Background", stopped.ModeLabel);
        Equal("stopped duration", "1 min", stopped.DurationText);
        Equal("stopped status label", "Stopped", stopped.StatusLabel);

        var failed = new HistoryVm(new HistoryEntry { Title = "", Mode = "guide", Status = "failed", Error = "boom", DurationMs = 900 });
        Equal("failed kind", StepKind.Failed, failed.Kind);
        Equal("failed title fallback", "(no task)", failed.Title);
        Equal("failed duration", "0.9 s", failed.DurationText);
        Equal("failed detail is the error", "boom", failed.Detail);
        Equal("failed mode label", "Guide", failed.ModeLabel);

        var empty = new HistoryVm(new HistoryEntry());
        Check("empty entry has no detail", !empty.HasDetail);
        Equal("empty ago", "", empty.AgoText);
        Equal("unknown mode is dry-run", "Dry-run", HistoryVm.ModeTitle("drive"));
    }

    private static void FormatTests()
    {
        Equal("under ten seconds", "4.2 s", HistoryVm.FormatDuration(4200));
        Equal("seconds", "45 s", HistoryVm.FormatDuration(45_000));
        Equal("minutes", "2.5 min", HistoryVm.FormatDuration(150_000));
        Equal("whole minutes", "2 min", HistoryVm.FormatDuration(120_000));
        Equal("hours", "1.5 h", HistoryVm.FormatDuration(5_400_000));
        Equal("zero", "0.0 s", HistoryVm.FormatDuration(0));
        Equal("just now", "now", HistoryVm.Ago(DateTime.UtcNow.AddSeconds(-1)));
        Equal("seconds ago", "20 s", HistoryVm.Ago(DateTime.UtcNow.AddSeconds(-20)));
        Equal("hours ago", "2 h", HistoryVm.Ago(DateTime.UtcNow.AddHours(-2)));
    }
}
