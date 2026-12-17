# Oasis Control

Oasis Control is a Tauri desktop launcher for managing multiple OasisBot accounts. Each account uses its own OasisBot profile, and sessions can be started or stopped from one dashboard.

## Features

- Add, edit, and remove accounts with a unique profile for each one.
- Start one account or all accounts; stop one session or all sessions.
- Pass the profile, saved login name, and character selection to OasisBot. The build applies a small upstream patch so `--account` selects the requested saved login and `--character` works independently.
- Store the account list and engine path locally in AppData. Oasis Control never stores game passwords.
- Embed the OasisBot engine and its matching source in the release executable. The engine is extracted automatically on first launch.
- Use a local `OasisBot.exe` instead of the embedded engine if desired.

> **Important:** The distribution is a single `.exe`, but it starts one separate OasisBot process and window for each account. This is a Tauri launcher and account manager, not a full port of the OasisBot UI and engine to Tauri. When Oasis Control closes, it stops the sessions it started.

## Build a single Windows executable

Build on Windows. Requirements:

- Node.js LTS and npm.
- Rust via rustup with the MSVC toolchain.
- Visual Studio Build Tools with the .NET desktop and C++ desktop workloads to build OasisBot from source.
- WebView2 Runtime on the target PC. The .NET runtime used by OasisBot is published self-contained and included in the executable.

Run in PowerShell from the repository root:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\build-one-exe.ps1
```

The script fetches OasisBot and its submodules, applies the account-selection patch, builds the x86 engine, packages the matching source, and embeds everything into the Tauri app. The resulting file is:

```text
src-tauri\target\release\oasis-control.exe
```

To use an existing local OasisBot source checkout instead of downloading it again:

```powershell
.\scripts\build-one-exe.ps1 -OasisBotSourceDir "C:/OasisBot"
```

The generated `OasisBot-Source.zip` is included in the extracted runtime and is also attached to the GitHub Release to accompany the bundled AGPL-3.0 engine.

## GitHub Releases

The `Windows Release` workflow builds the executable on a Windows GitHub Actions runner and uploads it directly to a GitHub Release. It does **not** upload or retain Actions artifacts.

- Push a version tag such as `v0.1.0` to build and publish a stable release.
- Push the configured development branch to publish a numbered `v0.1.0-preview.N` prerelease.
- Or run **Actions → Windows Release → Run workflow** and enter a release tag.

The tag must match the versions in `package.json`, `src-tauri/tauri.conf.json`, and `src-tauri/Cargo.toml`. The release contains the single-file app, the matching OasisBot source archive, and SHA-256 checksums.

## Preview and development

The browser preview runs in demo mode; live process controls are only available in the Tauri desktop app.

```bash
npm ci
npm run dev
```

For Tauri development on Windows:

```bash
npm run tauri -- dev
```

The development build does not include OasisBot automatically. Set the local `OasisBot.exe` path in Settings. Use `scripts/build-one-exe.ps1` for a distributable build with the engine embedded.

## Account credentials

Add account credentials inside OasisBot. In Oasis Control, enter the saved login name only if you want that saved login selected during automatic login. Each account must have a unique profile name; profile names accept English letters, numbers, spaces, hyphens, and underscores.

## OasisBot license

OasisBot is a separate project maintained by the Silkroad Developer Community and is licensed under **AGPL-3.0**. The build includes a third-party notice, the upstream license, the account-selection patch, and corresponding source. See the [official repository](https://github.com/Silkroad-Developer-Community/OasisBot) and [third-party notices](THIRD_PARTY_NOTICES.md) before redistributing a build.
