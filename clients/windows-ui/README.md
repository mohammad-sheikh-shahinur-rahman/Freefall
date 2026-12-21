# Freefall for Windows

A native Windows desktop app for Freefall: ask for a task, pick the mode,
watch what the agent does. It replaces the `cmd.exe` prompt of the preview
installer with a real window, while the capture, privacy and input rules stay
in the Rust engine (`freefall-windows.exe`) and the Python brain.

```
freefall-ui (Freefall.exe)  ->  freefall-windows.exe  ->  brain (loopback WebSocket)
```

The app never captures, reads or types anything itself. It starts the
installed engine with the same arguments the Start menu entry uses and shows
its output. The engine's consent question (`--yes`) is only passed after the
app's own consent card was accepted.

## Build and run

Needs the .NET 10 SDK on Windows. No NuGet packages.

```powershell
dotnet build clients/windows-ui/Freefall.Ui.csproj -c Release
dotnet run --project clients/windows-ui/Freefall.Ui.csproj
```

Publish a self-contained single-file build (no .NET runtime needed on the
target PC):

```powershell
dotnet publish clients/windows-ui/Freefall.Ui.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist/windows-ui
```

## Where the engine comes from

In order: the path set in Settings, `freefall-windows.exe` next to the app
(or in `..\bin`), `%ProgramFiles%\Freefall\bin\freefall-windows.exe`, a local
`clients\target\{release,debug}` build, and `PATH`. When the engine sits in
the installed layout (`..\brain\python\python.exe`), a task starts the bundled
brain by itself, exactly like the Start menu entry does.

## What is in the window

- **Ask** box with Enter to run, an example chip row when idle.
- **Mode** segments: Dry-run (default), Background (needs a target app),
  Guide. Drive stays disabled: the engine refuses it in the preview.
- **Target app** picker (visible in Background mode): visible top-level
  windows, minus the shell, `ApplicationFrameHost` and `WindowsTerminal`,
  which the engine refuses.
- **Consent card** shown before anything is shared (once per task by default;
  "Don't ask again until Freefall closes" remembers it for the session).
- **Now card** with the elapsed time, Stop, and the steps as the engine
  reports them, then the **Answer** card with Copy.
- **Recent** and a full History page, stored in
  `%LOCALAPPDATA%\Freefall\ui\history.json`.
- **Settings**: provider and API key (Windows Credential Manager), brain URL,
  time limit, theme, fake backends for trying the UI without capturing
  anything, and the engine path.
- Tray icon (open / quit) and one instance per user.

## Settings and keys

The app passes the provider as `FREEFALL_PROVIDER` to the engine it starts
(and `FREEFALL_DECIDER=local` for `fake:*` providers). A saved API key is
handed to the engine's child brain through the vendor's own environment
variable (`OPENROUTER_API_KEY`, `OPENAI_API_KEY`, `ANTHROPIC_API_KEY`,
`GEMINI_API_KEY`, ...), the same variables the brain reads on its own. The
key is stored as a generic Windows credential named `Freefall.Ui.ApiKey`.

Settings live in `%LOCALAPPDATA%\Freefall\ui\settings.json`.

## Icon

`Assets/freefall.ico` is drawn from the same drop shape as `docs/favicon.svg`
by `tools/make-icon.ps1`.

## Self-test

```powershell
Freefall.exe --self-test | Out-String
```

runs the decision logic without a window (output line parsing, exit-code
mapping, provider/vendor key mapping, engine argument building).
