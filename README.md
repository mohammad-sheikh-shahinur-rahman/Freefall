<h1 align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/freefall-logo-dark.png">
    <source media="(prefers-color-scheme: light)" srcset="assets/freefall-logo-light.png">
    <img src="assets/freefall-logo-light.png" alt="Freefall" width="320">
  </picture>
</h1>

<p align="center">
  <a href="https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/actions/workflows/ci.yml"><img src="https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="License: MIT"></a>
  <img src="https://img.shields.io/badge/Windows-EXE%20installer-0078D4" alt="Windows EXE installer">
  <img src="https://img.shields.io/badge/macOS-14%2B-black?logo=apple" alt="macOS 14 or later">
  <img src="https://img.shields.io/badge/Linux-preview-555555" alt="Linux preview">
</p>

<p align="center"><b>Talk, it clicks.</b></p>

<p align="center">
  <img src="assets/freefall-hook-talk-small.gif" alt="Freefall in motion: you say what you want, and Freefall flies to the right spot on screen and does it." width="420">
</p>

Freefall is an open-source voice and screen agent for Windows, macOS and Linux. You ask for a task, pick a mode, and watch what the agent does. It works with any model: OpenAI, Anthropic, Google Gemini, OpenRouter, DeepSeek or a model on your own machine.

This repository is my Windows build of Freefall: a native Windows desktop app (`Freefall.exe`) and an EXE installer made with Inno Setup 6.

## Download

**Version 0.3.0 — Windows x64, macOS (Apple silicon) and Linux x86_64**

<a href="https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/releases/latest/download/Freefall-Setup-0.3.0-x64.exe">
  <img src="https://img.shields.io/badge/Download-Windows%20Setup%20(EXE)-0078D4?style=for-the-badge&logo=windows" alt="Download Freefall Setup for Windows (EXE)">
</a>
<a href="https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/releases/latest/download/Freefall-macOS.dmg">
  <img src="https://img.shields.io/badge/Download-macOS%20(DMG)-000000?style=for-the-badge&logo=apple" alt="Download Freefall for macOS (DMG)">
</a>
<a href="https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/releases/latest/download/Freefall-linux-x86_64.AppImage">
  <img src="https://img.shields.io/badge/Download-Linux%20(AppImage)-FCC624?style=for-the-badge&logo=linux&logoColor=black" alt="Download Freefall for Linux (AppImage)">
</a>

[All releases](https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/releases) · [SHA-256 checksums](https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/releases/latest)

### How to install

1. Download `Freefall-Setup-0.3.0-x64.exe`.
2. Double-click it and approve the admin prompt.
3. It installs to `C:\Program Files\Freefall` and adds a **Freefall** shortcut in the Start menu.
4. Open **Freefall** from the Start menu.

What the installer puts in `C:\Program Files\Freefall`:

| File | What it is |
|---|---|
| `Freefall.exe` | The desktop app (WPF, self-contained single file, no .NET runtime needed) |
| `bin\freefall-windows.exe` | The Rust engine that captures the screen and sends input |
| `brain\` | Bundled Python 3.13 and the Freefall brain |
| `freefall.cmd`, `freefall-brain.cmd` | Command-line launchers |
| `LICENSE.txt` | MIT license |

The installer is not code-signed yet. Windows SmartScreen can ask you to confirm it on first run. Click **More info > Run anyway**.

### Files in this build

- `clients/windows-ui/` — the Windows desktop app (C#, WPF, .NET 10). Ask box, mode picker (Dry-run, Background, Guide), target app picker, consent card, live steps, history, settings, tray icon.
- `clients/windows/packaging/Freefall.iss` — the Inno Setup 6 script that builds the EXE installer.
- `clients/windows/packaging/build-msi.ps1` — stages the engine, the bundled brain and the launchers into `out\stage`.
- `clients/windows-ui/Freefall.Ui.csproj` — publishes the app as a single `Freefall.exe`.

## Build the Windows installer from source

Needs Windows x64, the .NET 10 SDK, a Rust MSVC toolchain, Python 3.13 (64-bit) and Inno Setup 6.

```powershell
# 1. Build the desktop app into dist\windows-ui\Freefall.exe
dotnet publish clients/windows-ui/Freefall.Ui.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -o dist/windows-ui

# 2. Stage the engine, the bundled brain and the launchers into clients\windows\packaging\out\stage
powershell -ExecutionPolicy Bypass -File clients/windows/packaging/build-msi.ps1 `
  -HostPython "C:\Path\To\Python313\python.exe"

# 3. Build the EXE installer
cd clients\windows\packaging
ISCC.exe Freefall.iss
```

Output: `clients\windows\packaging\out\Freefall-Setup-0.3.0-x64.exe`.

Step 2 also builds the MSI (`out\Freefall-0.3.0-x64.msi`). The EXE installer is the one to share.

## Features

- **Native Windows desktop app.** A real window with an Ask box, mode picker, target app picker, consent card, live steps and history.
- **Four modes.** Dry-run plans and shows what it would do. Background acts inside the target app and your pointer never moves. Drive uses the real mouse and keyboard (needs "Allow Drive mode"). Guide explains, points and draws, never acts.
- **Any model.** One `vendor:model` string picks the planner: OpenAI, Anthropic, Gemini, OpenRouter, DeepSeek, Ollama, LM Studio, vLLM or any OpenAI-compatible server.
- **Instant commands, no model.** "scroll down", "press ctrl+t", "type hello" and similar run through the same safety gate with no model call.
- **Commands run as they stream.** The planner writes one command per line, and each line runs as soon as it is complete.
- **Consent before the first frame.** The app names every hosted service that gets your screen, and sends nothing until you agree.
- **Safety first.** Sending, deleting, paying and entering passwords ask first. Esc twice stops everything. Password fields are never read.
- **No telemetry.** Timing logs stay on your machine. Frames go only to the providers you pick.

## Modes

| Mode | What it does | Your pointer | When you touch the mouse or keyboard |
|---|---|---|---|
| Dry-run | Plans the input and shows where it would act. Posts nothing. | untouched | the current command stops |
| Background | Acts in the target app through Accessibility, or sends input to that app only. | never moves | nothing: keep working in other apps |
| Drive | Uses the real mouse and keyboard. Needs "Allow Drive mode" in Settings. | moves | you take over: the command stops and held keys are released |
| Guide | Answers "how do I...?" and points, circles or highlights. Never clicks or types. | never moves | nothing |

In every mode, **Esc twice** within one second stops everything.

## Use any model

| Provider string | Uses |
|---|---|
| `openai:<model>` | OpenAI Responses API, streamed |
| `anthropic:<model>` | Anthropic Messages API, streamed |
| `gemini:<model>` | Google Gemini, streamed |
| `openrouter:<model id>` | any model on OpenRouter |
| `deepseek:<model>` | DeepSeek Chat Completions, streamed |
| `ollama:<model>`, `lmstudio:<model>`, `vllm:<model>`, `openai-compatible:<model>` | local or self-hosted servers |
| `gemini-live:<model>`, `openai-realtime:<model>` | realtime voice and screen models |

Keys are read from environment variables (`OPENAI_API_KEY`, `ANTHROPIC_API_KEY`, `GEMINI_API_KEY`, `OPENROUTER_API_KEY`, `DEEPSEEK_API_KEY`, ...). In the app, keys are stored in Windows Credential Manager.

## Command line

The installed package includes `freefall-windows` and `freefall-brain.cmd` on `PATH`.

```powershell
freefall-brain.cmd                            # start the brain on ws://127.0.0.1:8765
freefall-windows --text "search for Freefall in the browser"
freefall-windows --help
```

A run with `--text` prints the hosted services the brain reports and waits for Enter before the first frame. `--yes` accepts on the command line. `--fake` sends a test image, never your screen.

## Other platforms

The same repository also contains the macOS app (`app/`, Swift) and the Linux client and AppImage build (`clients/linux/`). Both are in preview and are on the [releases page](https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/releases/latest).

- **macOS:** download `Freefall-macOS.dmg` (macOS 14 or later on Apple silicon). Open the DMG and drag Freefall to Applications. The app is not notarized yet, so on first open use **System Settings > Privacy & Security > Open Anyway**. Build from source with `make app` (needs the Command Line Tools and Python 3.11+ or `uv`). Intel Macs are not supported.
- **Linux:** download `Freefall-linux-x86_64.AppImage`, run `chmod +x Freefall-linux-x86_64.AppImage` and start it. It needs X11 or Wayland. Build from source with `clients/linux/packaging/build-appimage.sh`.

## Safety and privacy

- **Background by default in the app.** Dry-run (posts nothing) and Drive (real mouse and keyboard) are one click away.
- **Asks only before what you cannot undo.** Sending a message or email, deleting, purchases, payments and entering credentials ask first, and so do quitting an app and closing a window or tab.
- **Your input wins.** In Drive and Dry-run, moving the mouse or typing stops the agent. Background keeps working while you use other apps, and Esc twice still stops it.
- **Passwords stay out.** Password and secure field values are never read or sent.
- **No telemetry.** Timing logs stay on your machine under `runs/`.

| What | Whole screen (default) | Private mode (one app) |
|---|---|---|
| Screen frames | Every window on the display | That app's windows only, the rest black |
| Accessibility text | The app being acted on; never password fields | That app only; never password fields |

Report vulnerabilities privately; see [SECURITY.md](SECURITY.md).

## Project structure

```
app/                        macOS app (Swift) and tests
src/freefall/               Python brain
clients/core/               Shared Rust core
clients/windows/            Windows engine (Rust) and installer scripts
clients/windows-ui/         Windows desktop app (C#, WPF)
clients/brain/              Rust brain helpers
clients/linux/              Linux client and AppImage packaging
protocol/                   Protocol definitions
scripts/                    Build and CI helpers
tests/                      Python tests
assets/                     Logos, screenshots and docs images
```

## Tests

```bash
make test          # Python tests, then Swift tests on macOS
make check-windows # Rust Windows client type-check
```

`clients/windows-ui/Freefall.exe --self-test` runs the desktop app's decision logic without a window.

## Credits

- Original Freefall project: [walidboulanouar/freefall](https://github.com/walidboulanouar/freefall)
- Freefall is an open-source project under the MIT License.
- Windows desktop app and EXE installer: **Mohammad Sheikh Shahinur Rahman**.

## License

MIT. See [LICENSE](LICENSE).
