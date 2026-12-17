# Yoinks for Windows

**An unofficial, convenient Windows build of the idea behind
[yoinks](https://github.com/pablostanley/yoinks) by Pablo Stanley** — a native
WinUI 3 downloader for video and MP3. Paste a link, pick a format, hit **Yoink**.

> **Not affiliated with the original project or its author.** `yoinks` by Pablo Stanley (MIT)
> is a terminal app; this repository is an independent graphical re-imagining for Windows,
> written from scratch in C# — no original JS code is included. Credits and licences:
> [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). This app's own code is MIT
> ([LICENSE](LICENSE), © 2026 VAKESA).

Built with C# 13, **.NET 10 (LTS)**, **WinUI 3 / Windows App SDK 2.7.2**, and Win32 interop
for the tray icon, global hotkey and window placement. The engine is
[yt-dlp](https://github.com/yt-dlp/yt-dlp) with FFmpeg for muxing and MP3 extraction.

```
Paste → Pick → Yoink → Done
```

---

## Download

Take the installer from the **[Releases](../../releases)** page:
`Yoinks-Setup-1.0.2-x64.exe` — a per-user install (no administrator rights required; installs
to `%LOCALAPPDATA%\Programs\Yoinks`, with Start-menu shortcut and uninstaller).

See [Install](#install) below for details. Builds are available as the GitHub release artifact
only; this repository contains the full source.

---

## Status

| Area | State |
|---|---|
| Build (Debug / Release) | 0 warnings, 0 errors |
| Unit tests | 386 passing |
| Integration tests (real yt-dlp + network) | 7 passing (opt-in) |
| Published self-contained app | Verified from `dist/` **and** from the extracted ZIP |
| End-to-end download | Verified live through the UI: YouTube MP4 (84.4 MB) + MP3 (7.0 MB), X/Twitter MP4 (21.2 MB) — `tools/drive-complete-flow.ps1` |

See [ACCEPTANCE.md](ACCEPTANCE.md) for the full acceptance matrix (passes 1–8), including
which items are verified and which are not.

---

## Install

Run `Yoinks-Setup-1.0.2-x64.exe` from the release page. The installer:

- installs **per user** to `%LOCALAPPDATA%\Programs\Yoinks` (no admin needed),
- creates a Start-menu shortcut (`Yoinks`) and, optionally, a desktop shortcut,
- writes an uninstaller that removes the app (settings in `%LOCALAPPDATA%\Yoinks` are kept
  unless you delete them yourself),
- carries the .NET 10 runtime and the Windows App SDK runtime — **nothing else to install**.

Uninstall via Windows *Settings → Apps → Yoinks → Uninstall*.

---

## Requirements on the user's machine

**Windows 10 1809+ or Windows 11, x64.** The install is self-contained: it carries the .NET 10
runtime and the Windows App SDK runtime next to the executable. No .NET, no WinUI runtime and
no Visual Studio are needed on a user's machine.

From source: `dist/Yoinks-win-x64/` is drop-in — run `Yoinks.exe`.

### External tools

Yoinks drives yt-dlp, which needs FFmpeg for merging streams and making MP3s, and a
JavaScript runtime (Deno) for full YouTube support. Tools are looked up in this order:

1. The path saved in settings
2. Files next to `Yoinks.exe`
3. `%LOCALAPPDATA%\Yoinks\tools\`
4. The system `PATH`

If something is missing the app says which tool and why it matters, and offers a path
picker in Settings. It never silently fails.

---

## Supported platforms

YouTube, X/Twitter, Instagram, TikTok, and anything else the bundled yt-dlp supports (1754
extractors in the bundled yt-dlp 2026.12.06). Only public material you have the right to save.

**Not every site works without a login.** The app passes links straight to yt-dlp and does not
use cookies or accounts, so sites that now demand authentication (Vimeo, Reddit, Instagram's
web client in some regions, age-restricted or private posts) will report an error instead of
downloading. **Threads is not supported at all**: the bundled yt-dlp has no Threads extractor, so
such links fail with `Unsupported URL` (the UI no longer advertises Threads). TikTok and Instagram
reachability also depends on your network/ISP.

Playlist links are reduced to their **first available item** (playlists as a feature are
out of scope for this version).

**Operating systems:** Windows 10 1809 (build 17763) or newer, Windows 11, x64 only.
Windows 10 support is technical (the Windows App SDK still runs there); Windows 10 itself
is past mainstream support, and this build was verified on Windows 11.

---

## Building

```powershell
# Restore + build everything
dotnet build Yoinks.sln -c Release -p:Platform=x64

# Unit tests (fast, offline)
dotnet test Yoinks.Tests\Yoinks.Tests.csproj -c Release

# Unit + integration tests (real yt-dlp, real network, ~40 s)
$env:YOINKS_INTEGRATION_TESTS='1'
dotnet test Yoinks.Tests\Yoinks.Tests.csproj -c Release

# Rust native backdrop (only if the DLL changed; the built DLL is copied automatically)
.\tools\build-native.ps1

# Self-contained publish
dotnet publish Yoinks\Yoinks.csproj -c Release -p:Platform=x64 -r win-x64 `
    --self-contained true -o dist\Yoinks-win-x64

# Zip it
Compress-Archive -Path dist\Yoinks-win-x64\* -DestinationPath dist\Yoinks-win-x64.zip
```

### Build the installer

```powershell
# requires Inno Setup 6 (ISCC.exe); pass its path if it is not on PATH
.\\tools\\build-installer.ps1 -InnoSetup 'C:\\Program Files (x86)\\Inno Setup 6'
# -> dist\\Yoinks-Setup-1.0.2-x64.exe
```

The source lives in `installer/Yoinks.iss` (per-user install to `%LOCALAPPDATA%\\Programs\\Yoinks`,
Start-menu shortcut, optional desktop shortcut, uninstaller). The script publishes the app,
copies the licence/notice files next to the binaries and compiles the installer.

`TargetFramework` is `net10.0-windows10.0.19041.0` with `TargetPlatformMinVersion` 17763,
so the app uses modern APIs when present and still runs on older Windows 10.

The animated gradient backdrop is rendered by a small native Rust library
(`native/yoinks-backdrop`, C ABI cdylib, built with `cargo build --release` via
`tools/build-native.ps1`; on this machine the GNU Rust target is used because the MSVC linker
lacks Windows SDK import libraries). `yoinks_backdrop.dll` (243 KB) ships next to the exe. If it
is missing, the app falls back to a static XAML gradient — no crash. The port is verified against
the previous SkSL shader with a golden diff: `tools/backdrop-verify`, report in
`docs/backdrop-port/REPORT.md`.

---

## Screenshots

| | |
|---|---|
| ![Main window, dark theme and animated gradient](docs/screenshots/ui-dark-900-final-aurora.png) | ![Format list with MP3 selected](docs/screenshots/formats-mp3-selected.png) |
| ![Light theme](docs/screenshots/ui-light-900-final-aurora.png) | ![Liquid glass mode](docs/screenshots/glass-page-dark.png) |
| ![Settings → Кастомизация](docs/screenshots/glass-tuning-dialog-dark.png) | ![Completion pill (Dynamic Island)](docs/screenshots/island-Dark-expanded.png) |

The UI is in Russian (as the app's audience is); the code, comments and docs are in English.
More captures live in [`docs/screenshots/`](docs/screenshots/).

---

## Project layout

```
Yoinks/                 WinUI 3 application (view + view model + services)
  App.xaml(.cs)         composition root, tray, hotkey, activation, theme
  Program.cs            custom Main: single-instance redirection before XAML starts
  Views/                MainWindow (native shell), MainPage (UI), SettingsDialog, DownloadIsland
  ViewModels/           MainViewModel, FormatRowViewModel, RelayCommand
  Services/             Theme, Clipboard, Hotkey, Tray, Shell
  Controls/             SquircleCard, EmojiText, SelectionState, AuroraBackground, TunableAcrylicBackdrop
  Interop/              P/Invoke (classified per API), KnownFolder resolution
  Themes/               Tokens, Light, Dark, Controls
  Assets/               Logo/icon

native/yoinks-backdrop/ Rust cdylib: shimmering gradient renderer (C ABI, no dependencies)
tools/backdrop-verify/  Golden diff: SkSL original vs Rust port + benchmark
tools/                  verification scripts (screenshots, UI automation, acceptance, installer)

Yoinks.Core/            Engine + logic with no UI dependency (100% unit-testable)
  Animation/            Spring — closed-form damped oscillator for the completion pill
  Appearance/           palettes, accent schemes, glass style rules, appearance rules
  Models/               VideoInfo, RawFormat, FormatOption, DownloadProgress, settings
  Formats/              resolution grouping, stream pairing, selector building
  Progress/             progress-line parser + multi-stream aggregator
  YtDlp/                argument builder, JSON parser, error classifier, service
  Tools/                binary discovery with version probing
  Files/                name sanitising, collision resolution, job temp folders
  Settings/             atomic JSON persistence with migration
  Text/                 URL validation, human-readable formatting

Yoinks.Tests/           xUnit: 386 unit tests + 7 opt-in integration tests
docs/                   probe captures, design notes, screenshots, port report
DESIGN.md               visual system (colour, type, layout, states, a11y)
ACCEPTANCE.md           acceptance matrix with honest PASS/UNVERIFIED marks
LICENSE                 MIT licence for this app's own code
THIRD_PARTY_NOTICES.md  credits: original yoinks (Pablo Stanley), DynamicIsland, Microsoft
                        runtimes, external tools, what is and is not bundled
installer/              Inno Setup script + build script for the Windows installer
```

---

## Design

The design system follows the Apple-inspired brief in
[`docs/design-foundation-apple.md`](docs/design-foundation-apple.md) (kept with the project as a design
reference; no Apple assets or fonts are used). `DESIGN.md` documents how it is applied: neutral triad `#000000` /
`#f5f5f7` / `#ffffff`, Near-Black Ink `#1d1d1f`, one blue family (`#0071e3` actions/focus,
`#0066cc` links, `#2997ff` on dark), Inter (the brief's SF Pro substitute) with Cascadia Mono
for technical values, purposeful radius tiers (field 10 / card 18 / capsule 24 / circle),
border-led fields and cards, capsule actions, and a circular sun/moon theme switch in the bar.
The content column is capped at 720px and centred; the primary action for a format list is
pinned above the footer. Cards are opaque, border-led surfaces; the one atmospheric layer is an
ambient **shimmering gradient backdrop** (saturated violet → blue-violet → purple → magenta →
coral-rose in dark, pastel dawn in light) with a theme-aware scrim for contrast. No glass cards.

Accessibility: every control has an accessible name, body text meets WCAG AA in both themes —
including copy on the gradient backdrop (worst-case local background: dark ≥5.28:1, light
≥4.70:1) — the format list is built from real buttons so it is keyboard- and screen-reader
navigable, focus is drawn as a closed four-sided blue outline on the field, and the in-app
«Анимация фона» / «Плавность смены темы» switches control the motion (Windows "Animation effects"
does not gate the backdrop).

Motion: hover/press fills (120–180 ms), animated selection tint on format rows (200/160 ms),
focus-outline fade, a 280 ms theme crossfade (snapshot of the old frame fades into the new
palette) and the slow backdrop shimmer (native Rust renderer, 0.65 ms/frame, ~3.8% of one core at
20 fps; pauses when the window is inactive and freezes when «Анимация фона» is off). The backdrop
shimmer and the theme crossfade are controlled **only by their in-app switches** — the Windows
"Animation effects" toggle does not gate them (it used to; on a PC with Windows animations off
that froze the gradient and made the speed slider look dead — pass 7 fix). Text and icon
glyphs are never scaled, translated or faded, so they stay crisp; state changes appear instantly.
When a download finishes, a Dynamic-Island-style pill drops down at the top-centre of the screen
(see below). The settings dialog opens in ~20 ms, Save returns in 7 ms, and the gear is responsive
~250 ms after a save; the tool version probes run in the background and off the UI thread. See
`DESIGN.md` §7 and §9 for measurements.

### Кастомизация (Settings → «Кастомизация»)

A second settings tab for appearance; everything previews live and is committed only on «Сохранить»
(«Отмена» restores the previous look):

- **Accent colour** — 8 presets, any custom `#RRGGBB`, or **«Из фона»**: a dynamic accent derived
  from the current backdrop palette (contrast-adjusted for light/dark). It colours primary
  buttons, quiet links, focus ring, progress and selections; labels flip between white and
  near-black so AA contrast is always kept.
- **Backdrop** — 5 gradient palettes (Фиалка, Океан, Сияние, Закат, Графит; each with a pastel
  light variant), a **speed** slider (0.25×–5×, шаг 0.05×), an **animation on/off** switch and three modes:
  **Градиент** (animated gradient), **Жидкое стекло** (system acrylic + translucent cards), and
  **Сплошной** (flat theme colour).
- **Theme crossfade** — on/off for the 280 ms dissolve between themes.

The logic lives in `Yoinks.Core/Appearance` (pure, unit-tested): `ColorMath` (hex, WCAG
luminance/contrast, contrast-safe adjustment), `AccentScheme` (presets, dynamic accent, labels),
`BackdropPalettes` (5-stop palettes), `AppearanceRules` (modes/speed/fallbacks). `PersonalizationService`
in the app turns them into brushes and backdrop parameters.

**About «Жидкое стекло».** It uses Windows' system acrylic (a custom tunable
`DesktopAcrylicController` backdrop): the window becomes transparent, cards/fields turn
translucent, and the OS blurs the desktop behind the app with a tint. It is a system material, not
a live `backdrop-filter` of other app windows. Windows only renders acrylic when **«Эффекты
прозрачности»** is enabled in Windows Settings → Personalisation → Colours; with that toggle off
the OS forces it opaque and glass shows as a flat panel (the in-app hint says so).

In glass mode the customisation tab shows **«Настройка стекла»**: **Яркость** (0–100),
**Прозрачность**, **Контраст**, **Плотность материала** (Тонкое / Базовое / Плотное) and
**Оттенок стекла** (Нейтральный / Акцент / Тёплый / Холодный), plus a reset button. Everything
previews live and persists. The default is brighter than the first pass. Windows does not expose
a numeric blur radius — only the three acrylic variants; the rest of the look (tint, opacity,
card density, borders, scrim) is controlled by the sliders. See `ACCEPTANCE.md` pass 6.

Settings JSON gains `accentMode`, `accentColor`, `backdropPalette`, `backdropSpeed`,
`backdropAnimated`, `backdropStyle`, `glassBrightness`, `glassTransparency`, `glassContrast`,
`glassDensity`, `glassTint`, `themeCrossfade`, `completionToast`; all have defaults so existing
files load unchanged.

### Уведомление о завершении загрузки (Dynamic Island)

When a file is saved, a small **pill drops from the top-centre of the screen** (a separate
borderless, always-on-top window — it appears even if Yoinks is hidden to the tray and never
steals focus). It shows the icon, «Файл сохранён» and format · size, then springs open into a
card with the title, the real file name and three actions: **«Открыть папку»**, **«Показать
файл»** (highlights it in Explorer) and **×**. Hover or click expands it immediately; it
auto-collapses and slides away otherwise. Width, height, corner radius and position are animated
with a small under-damped spring integrator (our own `Yoinks.Core/Animation/Spring.cs`), and the
window is clipped to the pill shape each frame with `SetWindowRgn`. The top-centre notification
pattern is inspired by [mihailkotovski/DynamicIsland](https://github.com/mihailkotovski/DynamicIsland)
(no code copied — see `THIRD_PARTY_NOTICES.md`). Toggle:
**Settings → Кастомизация → «Уведомление о загрузке»** (`completionToast`, default on). It is
shown only for verified completions, never for failures/cancels. See `DESIGN.md` §9.3 and
`ACCEPTANCE.md` pass 7.

---

## Keyboard

| Key | Action |
|---|---|
| `Ctrl+V` | Paste a link from the clipboard |
| `Enter` | Resolve the link / download the selected format / open the folder |
| `1`–`9` | Select a format from the list |
| `Esc` | Cancel the current operation |
| `Ctrl+Shift+Y` | Bring the window to the front from anywhere |

---

## Privacy

Local, single-user, no telemetry, no accounts, no cookies, no cloud sync. URLs are never
sent anywhere except to the service you asked to download from (via yt-dlp). Logs record
technical detail with query strings and tokens stripped.

## License

This application's own code and documentation are **MIT** — see [`LICENSE`](LICENSE),
`Copyright (c) 2026 VAKESA`.

It builds on the idea and name of **yoinks** by **Pablo Stanley** (MIT, © 2026 Pablo Stanley,
<https://github.com/pablostanley/yoinks>); the original project's licence text is reproduced in
[`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md). That file also credits
[mihailkotovski/DynamicIsland](https://github.com/mihailkotovski/DynamicIsland) as the visual
inspiration for the completion pill (no code copied — that repository declares no licence) and
lists bundled Microsoft runtime components and external tools (yt-dlp, FFmpeg, Deno) with their
own terms.

**Yoinks for Windows is an unofficial project** — not affiliated with, endorsed by or connected
to Pablo Stanley, mihailkotovski, Apple Inc., or any service the app can download from.
"Dynamic Island" is used descriptively only.

Downloading content may violate a platform's terms of service — save only what you have the
right to keep. The app itself only hosts a UI and drives yt-dlp; it does not host, provide or
endorse content and does not bypass paywalls or DRM.




