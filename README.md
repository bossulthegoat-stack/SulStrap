<p align="center">
  <img src="assets/Images/SulStrap.png" alt="SulStrap crest" width="160">
</p>

<h1 align="center">SulStrap</h1>

<p align="center">
  <b>A Romanian-flavoured Roblox bootstrapper — a full fork of <a href="https://github.com/KloBraticc/Voidstrap">Voidstrap</a>.</b><br>
  FastFlags, mods, custom themes and Roblox management, all under the Bucovina crest.
</p>

<p align="center">
  <a href="https://bossulthegoat-stack.github.io/SulStrap/"><b>🌐 Website</b></a> &nbsp;|&nbsp;
  <a href="https://github.com/bossulthegoat-stack/SulStrap/releases/latest"><b>⬇️ Download</b></a> &nbsp;|&nbsp;
  <a href="https://github.com/bossulthegoat-stack/SulStrap/releases"><b>Releases</b></a> &nbsp;|&nbsp;
  <a href="https://www.youtube.com/channel/UC-Q4kHD2B-6pv0HCYtOiAKA"><b>▶️ YouTube</b></a>
</p>

<p align="center">
  <img src="assets/Images/SulStrap-full-dark.png" alt="SulStrap — A Voidstrap Fork" width="82%">
</p>

---

## Download

Windows 10/11 (x64) — no .NET install needed, everything is bundled.

| File | Size | Notes |
|---|---|---|
| [`SulStrap-win-x64.zip`](https://github.com/bossulthegoat-stack/SulStrap/releases/latest/download/SulStrap-win-x64.zip) | ~81 MB | **Recommended.** Single portable `SulStrap.exe` inside, unzip anywhere. |
| [`SulStrap.exe`](https://github.com/bossulthegoat-stack/SulStrap/releases/latest/download/SulStrap.exe) | ~193 MB | Standalone self-contained executable. |

> [!NOTE]
> SulStrap is unsigned, so SmartScreen may warn on first run — click **More info → Run anyway**.
> Only download from this repository's releases or the [website](https://bossulthegoat-stack.github.io/SulStrap/).

After the first setup, SulStrap installs itself to `%LOCALAPPDATA%\SulStrap`, creates a desktop + Start menu
shortcut and registers itself as the `roblox:` / `roblox-player:` / `roblox-studio:` link handler. Settings and
saved sessions stay local to each Windows user — nothing is uploaded anywhere.

## Features

- **FastFlags editor** — tune Roblox with presets or your own flags, no hand-edited config files.
- **Mods & extensions** — mod management, community libraries and backups.
- **Themes** — built-in themes plus a full theme editor.
- **Roblox management** — install, update and launch Player or Studio with version/channel control.
- **Discord Rich Presence** — optional, shows SulStrap/Roblox activity.
- **Local & private** — config lives in `%LOCALAPPDATA%\SulStrap`; no accounts, no telemetry.

SulStrap is a rebranded fork: code, projects, namespaces, localisations and packaging were renamed from
Voidstrap to SulStrap. User-facing GitHub links, the website, help links, updates, news feed and Discord RPC
assets now point at the official SulStrap repo/site and YouTube channel — see [`SULSTRAP-NOTES.md`](SULSTRAP-NOTES.md)
for exactly what changed and which upstream data feeds were kept.

## Build from source

Requirements:

- Windows 10/11 x64
- [.NET SDK 11](https://dotnet.microsoft.com/) (pinned in `global.json`; the `LibreWPF.Sdk` MSBuild SDK restores from NuGet)
- Rust toolchain (`x86_64-pc-windows-msvc`) with Cargo on `PATH`
- Visual Studio Build Tools with the C++ workload (for the native crates)
- Git — clone with `--recursive` so the submodules under `external/` and `src/VirtualDisplay/virtualdisplay` are fetched

```powershell
git clone --recursive https://github.com/bossulthegoat-stack/SulStrap.git
cd SulStrap
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
dotnet build src\SulStrap.App\SulStrap.csproj -c Debug -p:SulStrapAllowMissingPacer=true
```

The app lands in `src\SulStrap.App\bin\Debug\net10.0-windows\win-x64\SulStrap.exe`.

To produce a single-file self-contained release:

```powershell
dotnet publish src\SulStrap.App\SulStrap.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:IncludeAllContentForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false
```

`-p:SulStrapAllowMissingPacer=true` skips the frame-generation (pacer) presence check if you don't need that
feature. The repo also contains the Android, Linux and macOS projects; they were renamed but are untested in
this fork.

## Credits

- **Voidstrap** by [KloBraticc](https://github.com/KloBraticc/Voidstrap) and contributors — the upstream project this fork is based on.
- **Bloxstrap / Fishstrap / Corestrap** lineage and all third-party libraries listed in [`THIRD-PARTY-NOTICES.txt`](THIRD-PARTY-NOTICES.txt).
- **Coat of arms of Romania** (public domain, Wikimedia Commons) — used in the earlier SulStrap insignia.
- The SulStrap crest (crown, painted Bucovina monastery, football in the tricolor) was built specially for this fork.

SulStrap is not affiliated with Roblox Corporation.

## License

Same as upstream — see [`LICENSE`](LICENSE) and the other `LICENSE.*` files.
