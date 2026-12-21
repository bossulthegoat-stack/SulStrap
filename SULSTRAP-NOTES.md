# SulStrap — fork notes

SulStrap is a rebranded fork of [Voidstrap](https://github.com/KloBraticc/Voidstrap).

## GitHub repo, site and releases

- Repository: <https://github.com/bossulthegoat-stack/SulStrap>
- GitHub Pages site (`docs/index.html`): <https://bossulthegoat-stack.github.io/SulStrap/>
- Releases (assets attached manually, because the exe is too big for git): <https://github.com/bossulthegoat-stack/SulStrap/releases/latest>
  - `SulStrap-win-x64.zip` (~81 MB, recommended)
  - `SulStrap.exe` (~193 MB, standalone)
- The site's download buttons use `releases/latest/download/<asset>` so they always point at the newest release with
  the same asset names. To publish a new version: build the clean single-file exe, then
  `gh release create vX.Y.Z dist\SulStrap.exe dist\SulStrap-win-x64.zip`.
- Upstream `.github` workflows/templates were removed so Voidstrap's automation (signing, winget, Crowdin,
  Discord, contributor bots) doesn't run on this fork. `.gitmodules` still points the submodules at KloBraticc's
  public repos.
- YouTube channel: <https://www.youtube.com/channel/UC-Q4kHD2B-6pv0HCYtOiAKA>. Channel art is
  `../branding/sulstrap-youtube-banner.png` (2560×1440, rendered from `../branding/youtube-banner.html`).

## Links inside the app

All user-facing SulStrap links point at this fork's repo and Pages site (`App.xaml.cs` constants drive most of
them: repo, releases, website, logo/RPC images, issues, donate, update feed and news feed):

- About links, Settings help links, exception dialog "report a bug", uninstaller, update checks, release notes,
  release list, news feed (`feed.json` in the repo root), Discord RPC assets, licence page and packaging metadata.
- Learn more dialog and About links popup link only to the official SulStrap YouTube channel and GitHub repo.
- About → Main contributors, Contributors, Translators (every language) and Supporters show `bossul653` / `none`.
- Upstream links intentionally kept: third-party/upstream attribution and data feeds the fork doesn't host
  (translations/binaries from `Voidstrap-Resources`, mods library `KloBraticc/voidstrap-mods-library`, skybox
  packs, channel list, custom themes, RiShade icons, VoidEdit downloads) and the upstream site backend used for
  mod votes / mod pages / game invites (`voidstrapp.pages.dev`).
- Windows auto-update expects a release asset named `SulStrap.exe` with a GitHub `sha256:` digest (both current
  release assets have one).

## What was changed for the rebrand

- **Code, projects and namespaces:** `Voidstrap` → `SulStrap`, `voidstrap` → `sulstrap`, `VOIDSTRAP` → `SULSTRAP`
  across source, XAML, `.resx` localizations, project/solution files, native helpers and packaging files.
- **Projects:** every `src/Voidstrap.*` project and folder is now `src/SulStrap.*` (`SulStrap.sln`, `SulStrap.App`, etc.).
- **Branding assets:** `SulStrap.ico`, `SulStrap.png`, `favicon (1).ico`, `Resources/IconSulStrap.ico` and
  `assets/Images/SulStrap.png` now use the SulStrap insignia (Romanian coat of arms on a tricolor shield,
  gold ring, midnight-navy badge).
- **Local data / settings paths** follow the new name (`%LOCALAPPDATA%\SulStrap`, etc.), so SulStrap runs
  with a clean profile alongside an existing Voidstrap install.

## Intentionally kept upstream (functional, not branding)

These strings still point at upstream infrastructure and were protected on purpose:

- Data feeds the fork doesn't host: `KloBraticc/Voidstrap-Resources` (translations/binaries), `KloBraticc/VoidstrapCustomThemes`
  (custom themes), `KloBraticc/Voidstrap-Roblox-Channels` (channel list), `KloBraticc/SkyboxPackV2` and
  `KloBraticc/SkyboxPatch` (skybox packs), `KloBraticc/ModsHub-Reworked-` (mod previews), `KloBraticc/RiShade`
  (RiShade icon), `KloBraticc/voidstrap-mods-library` (community mods), `KloBraticc/VoidEdit` (VoidEdit downloads)
- `voidstrapp.pages.dev` backend for mod votes, mod pages and game invites, `voidstrap.video`, Crowdin project
- `native/reshade_overlay` runtime contract: `VOIDSTRAP_RESHADE_*` env vars, `VK_LAYER_VOIDSTRAP_reshade`,
  `voidstrap-reshade` config paths, `voidstrap-fxcheck`, `.voidstrap-unsupported`
- Internal app identifiers (`io.github.KloBraticc.SulStrap` Linux desktop/package id, `KloBraticc.SulStrap` AUMID)
  so existing installs keep working across updates
- `external/` submodules unchanged (wpfui, RinColorPicker, Kiln, VoidEdit, VoidRender, mods library, virtualdisplay)
- Attribution links on the About page credits section, README and website footer

## Signing / publishing note

Application identity strings (Product, AssemblyName, RootNamespace, exe name) are all `SulStrap`, so Windows will
treat it as a separate app from Voidstrap. The build is unsigned; code signing is up to you.

## Build (verified on this machine)

Prerequisites: .NET SDK 11 (pinned by `global.json`), Rust toolchain with `x86_64-pc-windows-msvc`, Visual Studio
with C++ tools (for native crates), and the submodules under `external/` plus `src/VirtualDisplay/virtualdisplay`
(cloned shallow from `KloBraticc/*`).

```powershell
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
dotnet build src\SulStrap.App\SulStrap.csproj -c Debug -p:SulStrapAllowMissingPacer=true
```

Output: `src\SulStrap.App\bin\Debug\net10.0-windows\win-x64\SulStrap.exe`

Release builds additionally require `voidpacer.dll`
(`-p:SulStrapAllowMissingPacer=true` bypasses that check if you build without frame generation).

## Distributing SulStrap safely

Share **only** `dist\SulStrap.exe` (or `dist\SulStrap-win-x64.zip`).

Never share these — they contain your personal profile, not the app:

- `%LOCALAPPDATA%\SulStrap\` (settings, saved-account backups, cookies, logs, cached Roblox versions)
- `%LOCALAPPDATA%\SulStrap\Config\AppSettings.json`
- `%LOCALAPPDATA%\SulStrap\Backups\` / `Data\` (saved Roblox session `.dat` backups)
- `%TEMP%\SulStrap\Logs\` (logs include local paths and account/session details)
- your local checkout of the source tree if it has `obj/` or `bin/` build output (those can contain your Windows username in compiler/debug paths)

Account safety: SulStrap never embeds Roblox accounts in the executable. Saved sessions live only in
your local profile, and Roblox cookies are DPAPI-encrypted per Windows user, so copying them to another
PC or Windows account does not decrypt. Users of the shared exe sign in with their own Roblox account.

Build hygiene for releases: publish with

```powershell
-p:DebugType=none -p:DebugSymbols=false
$env:RUSTFLAGS='--remap-path-prefix=C:\Users\<you>=C:\build'
```

and verify the exe contains no local paths before sharing:

```powershell
$s=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes('dist\SulStrap.exe'))
$s.Contains('C:\Users\<you>')   # must be False
```

## Insignia source files

Current app logo (since 21 Dec 2026): **Bucovina crest** — `../branding/bucovina-crest.png` / `.svg`
(crown, painted Bucovina monastery, football wrapped in the tricolor ribbon, black + gold). It replaced the
earlier SulStrap coat-of-arms insignia in every branding spot, regenerated by `../tools/make-crest-icons.ps1`:

- `src/SulStrap.App/SulStrap.ico`, `favicon (1).ico`, `Resources/IconSulStrap.ico` (classic BMP/DIB frames, 16–256 px)
- `src/SulStrap.App/SulStrap.png` and `assets/Images/SulStrap.png`
- `build/Packaging/MacOS/SulStrap.icns`
- `android/.../mipmap-*/ic_launcher_foreground.png`, `ic_launcher_monochrome.png`, `drawable-nodpi/vs_logo.png`
- `assets/Images/SulStrap-full-dark.png` / `-light.png` wordmark banners

Older SulStrap insignia sources (kept outside the source tree in `../branding/`):

- `coat_of_arms_romania.svg` — official coat of arms of Romania (public domain, via Wikimedia Commons)
- `sulstrap-badge.svg` / `badge.html` — composed badge
- `sulstrap-insignia.png` — 1024×1024 master render
- `sulstrap-running.png` — screenshot of the app launching
