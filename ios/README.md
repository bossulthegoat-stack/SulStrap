# SulStrap for iOS

An iPhone/iPad companion app for [SulStrap](https://bossulthegoat-stack.github.io/SulStrap/), written in SwiftUI.

> **Honest limit:** Apple's sandbox does not let apps inject FastFlags into Roblox, patch Roblox's files, or install mods. SulStrap for iOS therefore keeps everything that *is* possible on iPhone: a full **FastFlag Studio** (presets, profiles, editor, JSON import/export to use with SulStrap on Windows or Android), a **game library with quick launch**, **SulStrap news**, **mod catalogs**, **themes** and **official links**.

## Features

- **Home** – SulStrap news from `feed.json`, quick actions, continue playing, popular games.
- **Library** – starter games plus add-by-PlaceId/link, live icons & player counts from Roblox, pinned games, search, launch in Roblox.
- **FastFlags (FastFlag Studio)** – profiles, 20+ presets modelled on SulStrap's Android presets (FPS caps, low-end/performance/quality, shadow/grass/blur tweaks, fast loading, MTU and more), add/edit/delete flags with type validation, import from clipboard or `ClientAppSettings.json`, export via the iOS share sheet, copy JSON.
- **Mods** – GameBanana, Kliko Mods, Skybox Pack V2 and SulStrap release links, plus a guide to how mods are applied on PC/Android.
- **More** – 5 themes (SulStrap Purple, Bucovina Gold, Blue, Orange, Mica), About (contributors `bossul653`, translators `bossul653`, supporters `none`, *Based on Voidstrap by KloBraticc*), official links, data reset options.

Everything stays on-device in `UserDefaults`; nothing is uploaded anywhere.

## Building

The project is generated with [XcodeGen](https://github.com/yonaskolb/XcodeGen) from `project.yml`:

```bash
cd ios
xcodegen generate
open SulStrap.xcodeproj
```

Or from the command line (unsigned device build):

```bash
xcodebuild -project SulStrap.xcodeproj -scheme SulStrap -configuration Release \
  -sdk iphoneos -derivedDataPath build \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="" build
```

The GitHub Actions workflow [`.github/workflows/ios.yml`](../.github/workflows/ios.yml) builds an **unsigned IPA** (`SulStrap-iOS-<version>-unsigned.ipa`) and a simulator build on every manual run and attaches the IPA to the selected GitHub release.

## Installing on an iPhone (without a Mac)

The IPA is unsigned. Pick one of these:

1. **Sideloadly / AltStore / SideStore** (Windows or Mac) – sign with your own free Apple ID. Free Apple IDs need the app re-signed every 7 days; a paid Apple Developer account signs for a year.
2. **TrollStore** (iOS 14.0–17.0, depending on device) – install the unsigned IPA directly.
3. **Build from source in Xcode** – set your own team and bundle identifier and run on your device.

These tools are not made by SulStrap; use them at your own risk and only install builds from the official GitHub releases.

## Screenshots

Real screenshots from an iPhone 16 Pro simulator (iOS 18.5) are on the [website](https://bossulthegoat-stack.github.io/SulStrap/#mobile) under "How it looks". They are captured in CI by [`.github/workflows/ios-screenshots.yml`](../.github/workflows/ios-screenshots.yml), which boots a simulator, launches each tab via the `SULSTRAP_SCREEN` / `SULSTRAP_DEMO` launch environment variables (no effect on normal launches) and uploads the PNGs as an artifact.

## Project layout

```
ios/
  project.yml            XcodeGen project definition
  SulStrap/
    SulStrapApp.swift    App entry point and appearance
    RootView.swift       Tab bar and onboarding gate
    HomeView.swift       Home tab
    LibraryView.swift    Library, game details, add-game sheet
    FastFlagsView.swift  FastFlag Studio
    FlagEditorView.swift Flag editor, presets, profiles, import, export
    ModsView.swift       Mod catalogs & modding guide
    MoreView.swift       Themes, About, links, data
    OnboardingView.swift First-launch welcome
    AppStore.swift       Persistence and state
    RobloxService.swift  Roblox public API lookups
    FlagCatalog.swift    Built-in FastFlag presets
    Models.swift         Data models
    Theme.swift          Brand colors and themes
    Components.swift     Shared UI pieces
    Assets.xcassets      App icon, crest, accent & launch colors
```

## Credits

Based on Voidstrap by KloBraticc. SulStrap is free and open source under GPL-3.0.
