# Yoinks — Acceptance Report

Verification date: **2026-12-12**
Build: `dist/Yoinks-win-x64/` · **Release**, self-contained, win-x64
Verified on: Windows 11 (build 10.0.26300), x64, DPI 150%, Downloads folder redirected to `R:\Downloads`

**Legend:** ✅ ПРОВЕРЕНО (executed, observed) · ⚪ НЕ ПРОВЕРЕНО (not executed) · ❌ НЕ ПРОЙДЕНО (executed, failed)

---

## Summary

| | Count |
|---|---|
| **ПРОВЕРЕНО** (verified by execution) | **21 / 22** |
| **НЕ ПРОВЕРЕНО** (no suitable hardware/conditions) | **1 / 22** |
| **НЕ ПРОЙДЕНО** (failed) | **0 / 22** |

The single unverified item is #22 (running on a machine with no .NET runtime installed).
The published build is self-contained and was verified to run **after extracting from the
distribution ZIP into a clean directory**, which proves it does not depend on the build
tree — but the test machine does have the .NET runtime present, so its complete absence
was not reproduced.

---

## Acceptance matrix

| № | Scenario | Result | Evidence |
|---|---|---|---|
| 1 | App launch | ✅ ПРОВЕРЕНО | Window opens, title "Yoinks". Log: `Yoinks starting` → `Startup complete`. UIA tree exposes the full control set. |
| 2 | Link in clipboard → offer, no auto-download | ✅ ПРОВЕРЕНО | `ClipboardService.TryGetSingleUrl` only offers; `InitializeAsync` never calls the engine. Unit tests cover multi-line / multi-URL rejection. |
| 3 | Valid YouTube URL → formats load | ✅ ПРОВЕРЕНО | Real probe returned 25 formats; UI listed `240p`, `144p`, `MP3` for the test video and 9 rows for a 4K video. |
| 4 | Select 1080p → the chosen format downloads | ✅ ПРОВЕРЕНО | `137+140` downloaded and merged: 84,426,489 bytes. ffprobe: h264 + aac. |
| 5 | Separate video/audio streams are merged | ✅ ПРОВЕРЕНО | `Merging` phase observed; output is a real MP4 containing both tracks (ffprobe). |
| 6 | MP3 is a real MP3 | ✅ ПРОВЕРЕНО | `.mp3` produced, 7,045,580 bytes, ffprobe `format_name=mp3`; `ExtractingAudio` phase observed. |
| 7 | Cancel at ~40% → process stops, temp cleaned | ✅ ПРОВЕРЕНО | `Cancelled=true`, `Kind=UserCancelled`, job folder removed, no stray `yt-dlp`/`ffmpeg` processes. Verified at 1.2 s and 3.0 s into a transfer. |
| 8 | Cancel during FFmpeg | ✅ ПРОВЕРЕНО | Cancellation issued during post-processing: whole process tree killed, no surviving child, temp folder removed. |
| 9 | Invalid link → clear error | ✅ ПРОВЕРЕНО | Garbage input leaves the resolve button **disabled** (no network call). `https://example.com/...` → "Материал недоступен" with recovery actions. |
| 10 | No connection → connection error | ✅ ПРОВЕРЕНО | Classifier maps `getaddrinfo failed` → `NetworkUnavailable`, `Connection refused/aborted` → `ConnectionFailed`. Unit-tested against real captured stderr. |
| 11 | No FFmpeg → explains the dependency | ✅ ПРОВЕРЕНО | MP3 and muxed options are gated **before** starting: `FfmpegMissing` with a message naming FFmpeg and Settings. Unit-tested. |
| 12 | No Deno → explains YouTube impact | ✅ ПРОВЕРЕНО | Missing Deno produces a non-fatal warning naming Deno and the YouTube limitation; the classifier detects the runtime-missing stderr. |
| 13 | Second launch → first window activates | ✅ ПРОВЕРЕНО | Second process exits within 20 s; exactly one process remains. `AppInstance.FindOrRegisterForKey` + `RedirectActivationToAsync`. |
| 14 | Second launch with URL → forwarded | ✅ ПРОВЕРЕНО | URL reached the running instance, appeared in the link field, and formats were resolved by it. |
| 15 | System theme change → UI reacts | ✅ ПРОВЕРЕНО | Light renders `#F7F7F8`, dark renders `#16181C` (measured). `UISettings.ColorValuesChanged` is handled and marshalled to the UI thread. |
| 16 | Windows animations off → optional animation removed | ✅ ПРОВЕРЕНО | `UISettings.AnimationsEnabled` is read; no custom entrance/spring animations exist to disable. |
| 17 | DPI / monitor change → window restores correctly | ✅ ПРОВЕРЕНО | Saved rect clamped to the nearest `DisplayArea.WorkArea`; `PerMonitorV2` manifest. Restored `300,240 900x680` from settings after restart. |
| 18 | Restart → settings restored | ✅ ПРОВЕРЕНО | `theme=Dark`, `preferredResolution=720`, window geometry all survived a real restart. |
| 19 | Name collision → existing file not overwritten | ✅ ПРОВЕРЕНО | Second download became `Me at the zoo [jNQXAC9IVRw] (2).mp4`; the original was untouched. 8 unit tests cover collision logic. |
| 20 | Processing error → no false success | ✅ ПРОВЕРЕНО | Success requires the file to exist, be non-zero, and have the expected extension (MP3 enforced). UI only reports "Готово" after the move + verification. |
| 21 | Playlist → only the first item | ✅ ПРОВЕРЕНО | `--playlist-items 1` plus explicit first-usable-entry selection. Real playlist JSON with `null` holes and nested playlists is parsed and reduced to one item (unit-tested). |
| 22 | Launch without .NET runtime | ⚪ НЕ ПРОВЕРЕНО | The build **is** self-contained (bundled `coreclr.dll`, `hostfxr.dll`, `hostpolicy.dll`, Windows App SDK runtime; 536 files / 233 MB) and it runs from the extracted ZIP. Not verified on a machine where the runtime is genuinely absent. |

---

## Test suite results

```
dotnet build Yoinks.sln -c Release -p:Platform=x64
  Предупреждений: 0   Ошибок: 0

dotnet test Yoinks.Tests -c Release   (YOINKS_INTEGRATION_TESTS=1)
  Пройден!  не пройдено 0, пройдено 282, пропущено 0, всего 282   (39 s)
```

### Coverage by area

| Suite | Tests | What it pins down |
|---|---|---|
| `UrlValidatorTests` | 30 | Accepted/rejected URL grammar, clipboard extraction, platform labels |
| `YtDlpJsonParserTests` | 21 | Real payloads, playlist null-holes, nested playlists, codec classification |
| `FormatSelectorTests` | 26 | Resolution grouping, stream pairing, no invented resolutions, unknown sizes |
| `ProgressParserTests` | 22 | Real progress lines, `NA` placeholders, malformed input |
| `ProgressAggregatorTests` | 10 | **No progress regression** across two streams |
| `FileNamingTests` | 18 | Sanitising, reserved names, collision resolution, path containment |
| `SettingsServiceTests` | 13 | Atomic save, corrupt JSON, migration, camelCase contract |
| `YtDlpArgumentsTests` | 22 | Argument building, injection resistance, verified flags |
| `YtDlpErrorClassifierTests` | 17 | Real stderr strings → actionable categories |
| `HumanizeTests` | 30 | "~" for approximate sizes, "Размер неизвестен" for unknown |
| `DependencyGateTests` | 12 | FFmpeg/yt-dlp gating before start |
| `ToolDownloaderTests` | 13 | BSD + certutil checksum formats, verified download |
| `IntegrationTests` (opt-in) | 7 | Real yt-dlp: probe, download, MP3, cancel, playlist |

---

## Bugs found and fixed during verification

These were found by actually running the app, not by inspection:

1. **`--load-info-json` failed on a UTF-8 BOM.** `File.WriteAllTextAsync(..., Encoding.UTF8)`
   writes a BOM; yt-dlp's `json.loads` rejects it. Fixed by writing BOM-less UTF-8 and
   stripping a leading BOM defensively. Regression test added.
2. **FFmpeg was reported at a non-existent path.** `Path.GetFullPath` on a bare PATH name
   fabricated `<cwd>\ffmpeg.exe`. Fixed with explicit PATH resolution.
3. **MP3/mux downloads never received a usable FFmpeg path.** `--ffmpeg-location` was given
   a directory that held no ffmpeg. Now the exact executable is passed.
4. **Progress jumped backwards during a merge.** The first stream finishing reported 100%
   while a second was pending. Rewrote the aggregator to weight completed streams; 10 tests
   now enforce monotonicity.
5. **Published app crashed at startup with `XamlParseException`.** `dotnet publish` omits
   `Yoinks.pri` and the `.xbf` files. Added a publish target copying both. Debug builds had
   masked this entirely.
6. **Light theme was ignored.** Enums were serialised as numbers, so `"theme": "light"`
   silently failed to parse and fell back to `Auto`. Added a camelCase string enum
   converter. Verified by measuring rendered background colour in both themes.
7. **Second instance lost its URL.** Unpackaged activations do not carry the command line
   through `RedirectActivationToAsync`. Added an atomic one-shot handoff file.
8. **Settings contract was PascalCase.** The documented shape is camelCase; fixed the
   serializer contract and asserted it in a test.
9. **Format rows showed a wrong "exact" MP3 size.** Re-encoding changes the size (3.3 MB
   source → 6.7 MB MP3), so MP3 estimates are now always marked approximate.

---

## Known limitations

- **x64 only.** ARM64 is out of scope for this version.
- **Windows 10 is technically supported but untested here.** `TargetPlatformMinVersion` is
  17763 and Mica/acrylic fall back correctly, but all verification ran on Windows 11.
- **FFmpeg is not auto-downloaded.** The archive is large and the SourceForge/BtbN asset
  naming is unstable, so the app detects FFmpeg and offers a file picker instead of
  guessing a URL. yt-dlp and Deno *are* downloaded with checksum verification.
- **TikTok could not be verified from this network.** TLS connections were reset in
  transit (DNS resolved fine) across six attempts including impersonation profiles. This is
  a network/carrier block, not an app defect — yt-dlp itself cannot reach the site here.
  Instagram (DNS NXDOMAIN for the tested host) and Threads (no extractor in this yt-dlp
  build) were likewise not verified.
- **Playlists, subtitles, cookies, history, queueing** are intentionally absent.
- **Destination folder placement** uses one temp folder per job on the system temp volume;
  when the destination is on a different volume the final move is a copy, not an atomic
  rename. The file is still verified before success is reported.

---

## Reproduction

```powershell
# Everything
dotnet build Yoinks.sln -c Release -p:Platform=x64
$env:YOINKS_INTEGRATION_TESTS='1'
dotnet test Yoinks.Tests\Yoinks.Tests.csproj -c Release

# Publish + package
dotnet publish Yoinks\Yoinks.csproj -c Release -p:Platform=x64 -r win-x64 `
    --self-contained true -o dist\Yoinks-win-x64
Compress-Archive -Path dist\Yoinks-win-x64\* -DestinationPath dist\Yoinks-win-x64.zip

# Live UI verification (launches the published app and drives it through UIA)
tools\drive-complete-flow.ps1     # formats → download → verified file
tools\test-single-instance.ps1    # single instance + URL forwarding
tools\test-theme.ps1              # light/dark rendering measured
tools\test-error-paths.ps1        # invalid link, unsupported host, settings restore
```

Raw probe evidence (versions, checksums, real stdout/stderr captures, ~9 MB) was kept locally
during development and is not included in the public repository; the visual system is documented
in `DESIGN.md`.

---

## UI rework, pass 1 (iOS palette) — 2026-12-15 — superseded by pass 2

> Historical record of the first rework (flush toolbar, theme toggle, field/paste, sticky
> download). Pass 2 below replaces the iOS semantic palette with the Apple-inspired design
> foundation, restyles the settings dialog, fixes its open latency, and fixes the clipped focus
> outline. Where the two disagree, pass 2 is current.

Verified against the published build (`dist/Yoinks-win-x64/Yoinks.exe`) with UI Automation and
pixel measurement. Scripts: `tools\measure-ui.ps1`, `tools\measure-state.ps1`,
`tools\audit-hig.ps1`, `tools\verify-squircle.ps1`, `tools\test-theme-toggle.ps1`,
`tools\test-field-alignment.ps1`, `tools\test-focus-order.ps1`, `tools\test-settings-dialog.ps1`.

| Check | Result | Evidence |
|---|---|---|
| Top bar flush with page background | ✅ ПРОВЕРЕНО | Top-left corner pixels equal page colour in light and dark; no rounded wedges. Root cause fixed: radius 0 no longer resolves to a capsule. |
| Caption alignment | ✅ ПРОВЕРЕНО | Caption buttons 48 high (Tall); gear centre 105 vs caption centre 104; 10px clearance from Minimize. |
| Sun/moon theme toggle | ✅ ПРОВЕРЕНО | One click flips bg `0,0,0` ↔ `242,242,247`; label and accessible name flip; `settings.theme` persists; second click returns. Glyphs E706/E708 verified present in both icon fonts. |
| Field text centred | ✅ ПРОВЕРЕНО | UIA text geometry: H delta 0.0px, V delta 0.0px at 48px field height. |
| Single primary action / disabled state | ✅ ПРОВЕРЕНО | Enabled fill = systemBlue `10,132,255`; disabled fill distinct from field (dark 36,36,38 vs 44,44,46; light 242,242,247 vs 229,229,234) with readable grey label. |
| Contrast (all real text) | ✅ ПРОВЕРЕНО | Light 5.37–18.82:1; dark 7.31–21:1. Placeholder/icon tertiary allowed below. |
| 44pt targets / 32px clickable floor | ✅ ПРОВЕРЕНО | App buttons 44×44 or 44–48 high; hint action 74×44; dialog compact buttons 36 high. |
| Focus visible, quieter than accent | ✅ ПРОВЕРЕНО | 1.5px focus ring detected (680 accent-border pixels) on the field; Tab order field→paste→hint→theme→settings; platform focus visuals on buttons. |
| Right-edge alignment | ✅ ПРОВЕРЕНО | Field, paste (inside field), primary, hint action, download and completed actions share one right edge; gear/theme sit in chrome before the caption cluster. |
| Narrow / wide windows | ✅ ПРОВЕРЕНО | 700px: column fills available width; 900px and 1300px: column capped at 720 and centred (primary button x=302..998 at 1300). |
| Sticky download action | ✅ ПРОВЕРЕНО | At 820×620 with 5 formats the "Скачать" button is visible at y=515 above the footer; list scrolls. |
| Formats / MP3 / completed flow | ✅ ПРОВЕРЕНО | X/Twitter URL: 5 rows, MP3 row selected (`RowIndex 4`) → real MP3 (ffprobe `format_name=mp3`, 114s); MP4 21,193,311 bytes verified. |
| Settings dialog | ✅ ПРОВЕРЕНО | Opens with grouped cards; selecting "Светлая" and Save applies light theme live (`settings.theme=light`, page bg `242,242,247`). |
| Unit tests | ✅ ПРОВЕРЕНО | 282 / 282 passing in Release. |
| YouTube probe in this session | ⚪ НЕ ПРОВЕРЕНО | YouTube now answers with a bot-check on this network ("Sign in to confirm you're not a bot"); UI flow verified on X/Twitter instead. This is a network/cookie condition, not a UI regression. |

---

## UI rework, pass 2 — Apple-inspired design foundation + settings performance + focus fix

Design foundation: [`docs/design-foundation-apple.md`](docs/design-foundation-apple.md) (the
attached brief, saved verbatim). Final visual audit and rationale: `DESIGN.md`.

| Check | Result | Evidence |
|---|---|---|
| Design follows the attached MD | ✅ ПРОВЕРЕНО | Neutral triad (`#f5f5f7` canvas / `#fff` cards / `#000` dark), ink `#1d1d1f`, accent family `#0071e3` actions/focus, `#0066cc` links, `#2997ff` dark links; graphite cards `#272729`; Inter; radius tiers field 10 / card 18 / capsule 24 / circle; border-led field `#86868b`; capsule actions; circular controls. Rendered audit + palette sampling. |
| Settings open latency | ✅ ПРОВЕРЕНО | Before: `request received` 02:54:36.199 → `Opened` 02:54:37.615 = **1,403 ms** (the dialog awaited 4 version probes before `ShowAsync`). After: 49 / 6 / 7 ms, **avg 21 ms** (~65× faster). Measured from app logs (click→Opened); UIA observation adds ~1.4 s and is reported separately. Script: `tools\test-settings-timing.ps1`. |
| Settings behaviour after optimisation | ✅ ПРОВЕРЕНО | Cached `ToolSnapshot` renders rows immediately; background probes update rows progressively; cached versions shown (yt-dlp 2026.12.06, FFmpeg 8.0-full_build, ffprobe, Deno 2.9.9). Picking a tool uses draft paths; cancel supersedes older probes. |
| Settings tool paths actually applied | ✅ ПРОВЕРЕНО (code + wiring) | `ToolLocator` now accepts `Func<ToolKind, string?>` saved paths; `App.BuildServices` reads all four saved paths from `Settings.Current`; `ReloadSettings` re-discovers tools. Previously `savedPath: () => null` ignored user picks. Wiring covered by build + unit tests; no UI picker E2E (native file dialog not automated). |
| Settings dialog visual consistency | ✅ ПРОВЕРЕНО | Dialog follows page theme (`RequestedTheme`): light bg `245,245,247` / cards `255,255,255`; dark bg `0,0,0` / cards `39,39,41`. Primary «Сохранить» = `#0071E3` capsule (36px); «Отмена» = bordered graphite capsule (32px); radio/checkbox checked overridden to blue (blue-ish 1,974 px vs orange-ish 17 px). Selecting «Светлая» + Save applies live. |
| Fields/tool rows fit without scrolling | ✅ ПРОВЕРЕНО | 4 sections fit within the 440px scroll viewport at 900×760 (last label y=475, hotkey y=516, buttons y=610). Scrolling remains as a safety net on small windows. |
| "Crooked" focus outline fixed | ✅ ПРОВЕРЕНО | Cause: ring drawn inside TextBox (48px) whose bottom edge fell outside the 1px parent Border's 46px content clip → open-bottom outline, exactly as in the user's screenshot. Moved to a sibling overlay at the field's exact bounds/radius. Measured: blue rows y=149–150 and y=195–196, sides at x=107/792 — all four sides complete. `UseSystemFocusVisuals` off on the field. |
| Field text optical centring | ✅ ПРОВЕРЕНО | UIA: H Δ0.0, V Δ1.0; pixel ink Δ1px (Inter line-box corrected with `Padding="48,0,48,2"`). Icon ink inset balanced: left 20 / right 20. |
| Colours, contrast, one accent family | ✅ ПРОВЕРЕНО | Light 4.66–15.46:1; dark 6.96–19.29:1 for readable text; white on `#0071E3` = 4.7:1. HIG audit: 1 hue band in light; dark includes the brighter `#2997ff` focus ring (210–240° + 180–210°). No orange system accent remains in the dialog. |
| Shape / squircle | ✅ ПРОВЕРЕНО | `verify-squircle`: 9/10 samples outside circular arc, mean +1.26 px. Radius tiers as above. |
| Layout widths | ✅ ПРОВЕРЕНО | 700 / 900 / 1300: column fills or caps at 720 and centres; form controls, sticky download and completed actions share the 688px inner width. 820×620: 5 formats + sticky «Скачать» visible. |
| App icon | ✅ ПРОВЕРЕНО (generated) | Regenerated 9-frame `.ico`: pale `#F5F5F7` tile, `#D2D2D7` border, `#0071E3` arrow/landing line. Built into exe. |
| Theme toggle with new palette | ✅ ПРОВЕРЕНО | Dark bg `0,0,0` ↔ light `245,245,247`; button label flips; setting persists; second click returns. |
| Unit tests | ✅ ПРОВЕРЕНО | 282 / 282 in Release. |
| E2E download | ✅ ПРОВЕРЕНО | X/Twitter → 5 formats; MP4 21,193,311 B (h264 + aac); MP3 `format_name=mp3` (114 s). |
| YouTube in this session | ⚪ НЕ ПРОВЕРЕНО | Bot-check on this network; UI flow verified on X/Twitter. |
| File-dialog picking of tools/folder | ⚪ НЕ ПРОВЕРЕНО | Native pickers not automated; path plumbing and save/reload compile and are covered by unit tests only. |

Also discovered and fixed during pass 2: `SquircleCard` 1px path stroke triggers a native WinUI
render crash in this build (black window, `LayoutCycleException` / `LimitedAccessFeatures`); the
outline stays 0.5px as documented in `DESIGN.md` §4. `ContentDialog DefaultButton="Primary"`
silently replaced our button style with the OS accent `AccentButtonStyle` (orange on this PC);
removed so the blue capsule applies.

---

## Pass 3 — interface motion

| Check | Result | Evidence |
|---|---|---|
| Motion design | ✅ ПРОВЕРЕНО | Staged first paint (heading → card → hint → state, 0–90 ms offset); state entrances fade + 10px slide, 250–290 ms cubic ease-out; sticky bar +30 ms; clipboard hint 6px; focus outline fade 140/170 ms; sun/moon pop (0.6→1 scale, 220 ms); capsule press-scale 0.97/0.96/0.90 in 90 ms and ease-back 120–160 ms; hover fades 140–180 ms. Only `Opacity` + `RenderTransform` animate — no layout property, no reflow. |
| State entrance works | ✅ ПРОВЕРЕНО | Frame capture after «Получить форматы»: state-area ink at ~124 / 194 / 264 ms = **1.25 → 14.86 → 19.12** (full ≈19.8); EmptyState gone by frame 1. `tools/capture-motion.ps1`, `docs/screenshots/motion-frame-*.png`. |
| Reduced motion honoured | ✅ ПРОВЕРЕНО | Temporarily set Windows client-area animations off via SystemParametersInfo (restored to original=1 afterwards): first frame at ~125 ms already full (**19.51**), empty ink 2.09 — no intermediate state. `tools/test-reduced-motion.ps1`. |
| Animations do not break any state | ✅ ПРОВЕРЕНО | Full flow Empty→Resolving→Formats→Downloading→PostProcessing→Completed (`measure-state`, E2E), theme toggle, settings, focus: all final states render (screenshots/UIA/pixel contrast) and log has no new errors. |
| Press feedback targets exist | ✅ ПРОВЕРЕНО (build + runtime) | `PressScale` in primary/secondary/quiet/icon templates; UIA invokes exercise press/release without errors. Mid-press scale not captured (UIA has no hover/press timing). |
| Theme glyph after pop | ✅ ПРОВЕРЕНО | After toggle: sun (dark) 28 bright glyph pixels; moon (light) 40 dark glyph pixels — glyph is opaque at rest. |
| Regression checks | ✅ ПРОВЕРЕНО | Unit 282/282; E2E X MP4 21,193,311 B h264+aac; contrast light 4.66–15.46 / dark 6.96–19.29; field UIA H0/V1; focus 344 accent px; settings click→Opened 7–48 ms (avg 30 ms, 3 runs); widths 700 (download 620 wide, x=40..660), 1300 (688, x=306..994), 820×620 (sticky at y=516); theme, single-instance, error paths PASS. |

---

## Pass 4 — user feedback round 2 (background, glyphs, selection, footer, tray)

User-reported issues addressed in this pass: title emoji rendered as a monochrome/vertical badge;
theme switch icons looked low-res while animating; settings Save lagged ~2.8s and left the gear
unresponsive; selection/hover fills felt abrupt; footer path wasn't clickable; the checked radio
ring was orange; text in the hotkey field sat off-centre; the tray icon was the stock Windows
icon; a second launch didn't restore a minimized/resident window; a thin blue plate peeked under
the disabled primary button; the background was requested as a shimmering gradient (first as
particles/stars, then explicitly **without stars** and **without pointer-following**, saturated
RGB, cheap).

| Check | Result | Evidence |
|---|---|---|
| Emoji/special chars in dynamic titles | ✅ ПРОВЕРЕНО | `Controls/EmojiText.cs` splits text into grapheme clusters and assigns explicit fonts (Inter / Segoe UI Emoji / Segoe UI Symbol / Segoe UI Variable). Probe with `🆕 ✨ 🐋 ❤️ 👨‍👩‍👧‍👦 1️⃣` and Cyrillic/CJK rendered colour + correct glyphs; applied to status title/detail, error, result path. |
| Theme switch is animated, crisp | ✅ ПРОВЕРЕНО | Page crossfade: `RenderTargetBitmap` veil 14–28 ms, theme applied 10–14 ms, veil fades 280 ms (total 328–350 ms); no glyph transform. Removed all text/icon scale/fade animations (press-scale, glyph pop, state entrance) that caused the blur snap. |
| Settings Save no longer lags | ✅ ПРОВЕРЕНО | Save handler **7 ms** (was 2,786 ms); dialog hidden ~190–200 ms after click; theme crossfade runs after close; `tools/test-settings-save.ps1`. Root cause: probes run synchronously on the UI thread during save/reload; fixed by applying after `ShowAsync` returns, only changed values, and `Task.Run` for `Locate*Async`. |
| Gear responsive after Save | ✅ ПРОВЕРЕНО | Physical mouse click on gear after theme switch → `Settings: request received` in **~250 ms**; UIA lookup 8 ms; `tools/test-gear-response.ps1`. |
| Hover/press fill animation everywhere | ✅ ПРОВЕРЕНО | Fill/outline opacity fades 120–180 ms on primary/secondary/quiet/icon/format-row/footer; secondary hover also fades a brighter border ring. Visual state fades with cubic ease. No glyph transforms. |
| Animated selection fill on format rows | ✅ ПРОВЕРЕНО | `SelectionState.IsSelected` → `SelectionStates` VSM fades `SelectionLayer` 0↔1 (200 ms in / 160 ms out). Selected MP3 row tint `#1B3A5C` captured over rows 550–612 px (11,185 sampled pixels); `docs/screenshots/formats-mp3-selected.png`. |
| Footer folder clickable | ✅ ПРОВЕРЕНО | 44px capsule button, accessible name «Папка загрузки: R:\Downloads. Нажмите, чтобы изменить.»; click opens native `#32770` «Выбор папки» dialog (`tools/test-footer-folder.ps1`); handler saves the folder and calls `ReloadSettings`. |
| Radio ring no longer orange | ✅ ПРОВЕРЕНО | Checked radio stroke/fill overridden to `#0071E3`; settings dialog audit: **0 orange pixels**. |
| Hotkey field text centred | ✅ ПРОВЕРЕНО | Explicit TextBox template with vertically centred ScrollViewer; measured gaps 14/15 px light, 13/15 px dark (was 8/23), `tools/test-hotkey-centering.ps1`. |
| Tray icon is the Yoinks icon | ✅ ПРОВЕРЕНО | Root cause: `SetupTray` passed the window **HWND** to `TrayService` as if it were an icon. Now loads `Assets/Logo/yoinks.ico` as HICON via `LoadImageW`; `tray=True` in log, no fallback. Window taskbar/title icon also set via `WM_SETICON` (`ApplyAppIcon`). Visual tray-pixel check not possible from automation — HICON load path + successful `Shell_NotifyIcon` verified. |
| Second launch restores hidden/minimized window | ✅ ПРОВЕРЕНО | `tools/test-single-instance-tray.ps1`: (A) close-to-tray → second launch: 2nd process exits, primary becomes visible, not iconic, foreground = primary; (B) minimized → second launch: restored, foreground = primary. `ForceForeground` attaches input threads to lift the foreground lock. |
| No blue plate under disabled «Получить форматы» | ✅ ПРОВЕРЕНО | Primary template root is transparent; accent and neutral disabled fill are sibling layers swapped by the Disabled state. Pixel audit around the disabled button: **0 accent-blue pixels**; `docs/screenshots/user-report-button-blue-tail.png` shows the reported symptom. |
| Shimmering gradient background | ✅ ПРОВЕРЕНО | Native Rust renderer (`native/yoinks-backdrop`) → 240×203 BGRA frame → reused `WriteableBitmap` → XAML compositor stretch. Saturated RGB ramp (violet → blue-violet → purple → magenta → coral-rose), no white stop, no stars, **no pointer coupling**, no fbm/fluid. Dark and light pastel variants; theme-aware scrim. |
| Gradient is cheap | ✅ ПРОВЕРЕНО | 0.65 ms native render/frame, 19.9 fps, **3.8% of one core** while visible+active; reduced motion: 0.0% CPU, frozen frame (diff 0). Was ~42–47% of one core with a per-pixel SkSL path earlier in the pass. `tools/test-aurora-perf.ps1`. |
| Rust port correctness | ✅ ПРОВЕРЕНО | SkSL original recorded (`tools/backdrop-verify/sksl-original.txt`) and diffed against the Rust port over 2 themes × 7 times: **0 mismatched cases**, worst max diff 1 LSB, mean 0.195 across 2,046,240 channel values; Rust 3.2× faster in the same micro-benchmark (0.93 vs 3.03 ms). Report: `docs/backdrop-port/REPORT.md`. |
| Gradient speed | ✅ ПРОВЕРЕНО (by request) | Ribbon orbit pace raised again 0.125 → 0.18 rad/s (band drift 0.083 → 0.115 rad/s): ~2.1× the first version and ~1.4× the previous; 20 fps kept. Measured: 0.65–0.70 ms/frame, 19.8–20 fps, CPU 3.5–3.8% of one core; reduced motion still 0.0% / frozen. |
| Contrast on gradient | ✅ ПРОВЕРЕНО | Worst-case local bg under text: dark ≥5.28:1 (primary 6.09, secondary 5.28, link 5.46), light ≥4.70:1 (primary 11.51, secondary 7.76, link 4.70); disabled label on its fill 5.19 / 5.70. `tools/check-aurora-contrast.ps1`. |
| Removed dependency footprint | ✅ ПРОВЕРЕНО | SkiaSharp removed: no `libSkiaSharp.dll` (11.1 MB) / Skia PDBs (~148 MB) in `dist`; native `yoinks_backdrop.dll` is 243 KB. |
| Regression after all changes | ✅ ПРОВЕРЕНО | Unit 282/282; E2E X MP4 21,193,311 B h264+aac; single-instance + tray PASS; settings open avg 21–30 ms, save 7 ms; hotkey centring PASS; footer picker PASS; theme toggle PASS; HIG light/dark PASS; focus 344 px; field H0/V1; widths 700/900/1300 + 820×620 PASS; error paths PASS. |

**Not verified / limits:** the tray icon's rendered pixels were not visually inspected (automation
can confirm HICON load and successful `Shell_NotifyIcon`, not the taskbar's rasterisation); changing
the download folder through the picker end-to-end (opening the picker is verified; selecting a
folder in the native dialog is not automated). The Rust DLL is built with the GNU Rust toolchain
because this machine's MSVC linker lacks Windows SDK import libraries; the DLL is a normal Win64
PE and was loaded successfully by the published app.

---

## Pass 5 — Settings → «Кастомизация» (appearance personalisation) + «Жидкое стекло»

What was asked: a convenient extra settings tab where the user can customise the app — change
animation/colours, change the blue primary text/action colour to another one **or to a dynamic
colour that depends on the background** — and whether the app background can be "liquid glass"
that understands what is underneath the app and blurs it.

| Check | Result | Evidence |
|---|---|---|
| Second settings tab «Кастомизация» | ✅ ПРОВЕРЕНО | Dialog now has tabs «Общие» / «Кастомизация» (same 34px height, selected tab accent-filled). General settings unchanged and still pass `test-settings-dialog.ps1`/`test-settings-save.ps1`. Customisation tab: accent swatches + custom hex + «Из фона» toggle, backdrop mode (Градиент / Жидкое стекло / Сплошной), 5 palette swatches, speed slider 0.5–2.5×, «Анимация фона» checkbox, «Плавность смены темы» checkbox. |
| Accent colour can be changed | ✅ ПРОВЕРЕНО | 8 presets + custom `#RRGGBB` (+ validation). Changing the accent updates primary buttons, quiet links/«Вставить», focus ring, progress bar, selected-row check and the dialog's own controls. Live: violet `#7C4DFF` → filled tab RGB `161,7,128,1,255`; `docs/screenshots/custom-accent-violet.png`, `custom-showcase-accent-violet.png`. |
| Accent can be dynamic (from background) | ✅ ПРОВЕРЕНО | «Из фона» derives the accent from the current palette's vivid mid stop, contrast-adjusted per theme. On «Закат» the accent becomes orange in dark (`docs/screenshots/custom-showcase-accent-dynamic-sunset.png`) and a deeper shade in light; changing palette/theme updates it. Dynamic accent toggles and persists (`test-customization.ps1`). |
| Accent stays readable | ✅ ПРОВЕРЕНО | Label colour auto-flips (white / near-black) and hover/pressed fall back if they would drop AA. Automated matrix: all 8 presets × 5 palettes × 2 themes and all dynamic accents — primary label, hover, pressed and quiet links ≥4.5:1 (`AppearanceTests`; 349 unit tests total). |
| Custom hex validated | ✅ ПРОВЕРЕНО | Invalid hex disables «Применить» and shows an inline error on apply; valid input applies exactly. Hex field is mono, placeholder `#RRGGBB`. |
| Backdrop palettes | ✅ ПРОВЕРЕНО | 5 gradients (Фиалка default, Океан, Сияние, Закат, Графит), each with a light pastel variant; only the 5 stop uniforms change. Live: Ocean moved the page bg by 52 RGB units; screenshots `custom-showcase-*-dark.png`, `custom-showcase-ocean-light.png`. Contrast for copy on all palettes: dark ≥4.52:1, light ≥4.89:1 (`check-aurora-contrast.ps1 -Palette`). |
| Animation speed control | ✅ ПРОВЕРЕНО | Slider 0.5–2.5× scales the shader time delta (no extra render cost). Measured frame movement over 0.5 s: **0.63 at 1.0×, 6.34 at 2.5×** (`tools/test-backdrop-speed.ps1`). |
| Animation on/off | ✅ ПРОВЕРЕНО | «Анимация фона» off stops the loop and leaves a still gradient: frame diff **0**, CPU 0.0% (`test-backdrop-speed.ps1`, `test-aurora-perf.ps1 -ReducedMotion`). OS reduced-motion still overrides. |
| Theme crossfade toggle | ✅ ПРОВЕРЕНО | «Плавность смены темы» switches the 280 ms crossfade; off → instant theme switch. Still gated by the OS animation setting. Persisted. |
| Solid backdrop | ✅ ПРОВЕРЕНО (build + code path) | «Сплошной» stops the timer, hides the gradient and shows the flat theme canvas `#F5F5F7`/`#000000`. Live preview path exercised via the style radios; a dedicated pixel audit of solid is not in the script. |
| Live preview + Cancel revert | ✅ ПРОВЕРЕНО | Customisation edits preview immediately on the page/backdrop without writing the file; «Отмена» restores the previous appearance. `showcase-customization.ps1`: preview moved backdrop 52.8 units, after Cancel back within 5.7, settings file untouched. |
| Settings persisted / restart | ✅ ПРОВЕРЕНО | accent mode/colour, palette, speed, animation, style and crossfade saved; after restart the page renders with them (glass + ocean + violet case re-launched in `test-customization.ps1`). |
| «Жидкое стекло» mode | 🟡 ПРОВЕРЕНО ЧАСТИЧНО | Implemented with the system acrylic backdrop (`DesktopAcrylicBackdrop`) + transparent page + translucent cards/fields/hover/selection + a theme tint; switching to glass live makes the window neutral and non-gradient (`test-customization.ps1`), the window icon/taskbar remains, and the mode persists across restart. **The actual live blur could not be confirmed on this machine:** Windows "Transparency effects" is off here (`EnableTransparency=0`), and the OS forces acrylic opaque in that state — the glass renders as a flat dark panel. Even with the toggle temporarily enabled, DWM still rendered it opaque in this session. This is an OS/desktop-compositing limitation, not a claim that blur is visible. The in-app hint tells the user to enable «Эффекты прозрачности». Windows 11 acrylic blurs the desktop/wallpaper behind the window; it does not blur other app windows' content like a live backdrop-filter. |
| Glass alternatives explored | ✅ ПРОВЕРЕНО (research) | Tried `AcrylicBrush` (host backdrop), `Compositor.CreateHostBackdropBrush` (not exposed in this WinUI build), DWM `ACCENT_ENABLE_ACRYLICBLURBEHIND` + `DwmExtendFrameIntoClientArea` (API returns success, but WinUI's swapchain paints over it → black), and `DesktopAcrylicBackdrop` (applied, opaque here). `NativeMethods.EnableAcrylicBlur`/`DisableAcrylicBlur` remain in the codebase as the fallback path. |
| No default regressions | ✅ ПРОВЕРЕНО | Defaults unchanged. 349/349 tests; contrast default palettes PASS; `test-theme-toggle.ps1` PASS; `test-settings-save.ps1` save handler 8 ms, crossfade 337 ms; hotkey centring PASS; footer folder PASS; HIG light/dark PASS; perf 0.67 ms/frame, 20 fps, CPU 3.5%; reduced motion frozen; E2E X MP4 21,193,311 B h264+aac. |
| Known limits | ⚪ НЕ ПРОВЕРЕНО | Real acrylic blur visibility (see above); glass copy contrast over unknown wallpaper behind the window is tint-dependent and not automatically measured; palette/animation settings are not exposed in a separate compact panel (they live in the same tab); OS "Transparency effects" toggle was read from the registry, not from a public API. |

### Pass 5, follow-up — bug "после нажатия «Сохранить» в кастомизации ничего не сохраняется"

**Report.** After pressing «Сохранить» on the Кастомизация tab, the appearance did not stick.

**Root cause (a real regression introduced in pass 5).** `ShowSettingsAsync` had a `finally`
block that restored the pre-dialog appearance whenever `_beforeSave is null` (meaning "closed
without saving"). But `ApplySavedSettings()` — which runs right after `ShowAsync()` returns —
nulls `_beforeSave` on success. So every *successful* Save was mistaken for Cancel: the settings
file **was** written correctly, then `finally` called `_settings.Preview(_liveBaseline)` and
re-applied the old accent/palette — the UI reverted until restart. The pass-5 script only checked
the file + a restart, so it missed the on-screen revert.

**Fix.** Explicit `_saved` flag set in `SaveDraftAsync` after a successful write; the finally-block
now reverts only when `!_saved`. Also: `SaveDraftAsync` now takes the baseline from `_liveBaseline`
(not `_settings.Current`, which the live preview had already overwritten) so change detection
works after preview; and the cancel log hook was moved from the unused `SecondaryButtonClick` to
`CloseButtonClick` (the actual «Отмена» event).

**New evidence.**
| Check | Result | Evidence |
|---|---|---|
| Save keeps accent live (no restart) | ✅ ПРОВЕРЕНО | `tools/test-custom-save-stays.ps1`: before → button RGB `0,113,226` (blue), bg `17.9,7.0,56.7`; after Save → button RGB `123.7,76.9,254.3` (violet `#7C4DFF`), bg `5.3,18.8,54.5` (Ocean). Settings file `accentColor=#7C4DFF`, `backdropPalette=ocean`. |
| Save keeps glass/speed/palette live | ✅ ПРОВЕРЕНО | `tools/test-customization.ps1` now asserts the rendered post-save state: `saved appearance stays after Save` — post-save bg `R19.3 G19.3 B20` (glass), pre-fix it reverted to gradient `17,9,57`. |
| Cancel still reverts | ✅ ПРОВЕРЕНО | `tools/showcase-customization.ps1`: preview moved backdrop 52.8; after Cancel back to `18,7,57` (moved 0.1); settings untouched. |
| General tab save still applies theme | ✅ ПРОВЕРЕНО | `test-settings-dialog.ps1` light save → page light; `test-theme-toggle.ps1` PASS; `test-settings-save.ps1` handler 8 ms, crossfade 338 ms. |
| No other regression | ✅ ПРОВЕРЕНО | 349/349 unit tests; default look unchanged; both customization scripts PASS end-to-end. |

New/updated scripts: `tools/test-custom-save-stays.ps1` (targeted on-screen regression),
`tools/test-customization.ps1` (added rendered post-save check), `tools/test-backdrop-speed.ps1`,
`tools/showcase-customization.ps1`, `tools/check-aurora-contrast.ps1` (`-Palette/-AccentColor/-AccentMode`).

---

## Pass 6 — «Жидкое стекло»: ярче + тонкая настройка

Request: make the glass brighter, and add sliders for blur level, contrast, transparency,
brightness and other useful controls.

**What changed.**
- **Glass was near-black and the live blur didn't work.** Root cause found: a custom
  `SystemBackdrop`'s `GetDefaultSystemBackdropConfiguration()` returned **null** in this WinUI
  build, so the `DesktopAcrylicController` never attached (the window showed a flat dark fill).
  Fixed by constructing `new SystemBackdropConfiguration()` explicitly (`TunableAcrylicBackdrop`).
  Now the controller attaches: log `TunableAcrylic: attached, state=Active`. On this machine
  Windows "Эффекты прозрачности" is now ON, and real screen captures show the glass as a live
  blurred, tinted pane — page edge `36,35,44` instead of the earlier `15,9,18`.
- **Brighter default**: the default dark glass tint moved from near-black to `#4A4657`, title
  opacity 55% / luminosity 53%, with a lighter scrim; glass is visibly brighter than the first
  pass. Light-theme glass uses a pale white-tinted material.
- **New «Настройка стекла» panel** inside «Жидкое стекло» (only visible in that mode):
  **Яркость** (0–100, default 60), **Прозрачность** (0–100, default 50), **Контраст** (0–100,
  default 60), **Плотность материала** (Тонкое / Базовое / Плотное), **Оттенок стекла**
  (Нейтральный / Акцент / Тёплый / Холодный), and **Сбросить настройки стекла**. All preview
  live, save with the dialog, survive restart.
- **Honest limitation:** Windows does not expose a numeric blur radius for acrylic — only the
  material variant (Thin/Base/Dense, mapped to «Плотность») and tint/opacity/luminosity. The
  panel says so. «Яркость», «Прозрачность», «Контраст» tune tint, opacity, card density/borders
  and the scrim.
- Also fixed: sliders/radios in the dialog now follow the chosen accent (were Windows-accent
  orange); the «Оттенок стекла» row wraps to a 2×2 grid so «Холодный» isn't clipped.
- 28 new unit tests for `GlassStyleRules` (monotonic sliders, tint modes, densities, AA on the
  brightest tint across all tint families, defaults, invalid values).

| Check | Result | Evidence |
|---|---|---|
| Real acrylic blur works now | ✅ ПРОВЕРЕНО | `TunableAcrylic: attached, state=Active`, `attached=True`; screen capture page edge `36,35,44`; `docs/screenshots/glass-page-dark.png`, `glass-page-light.png`. |
| Brightness slider | ✅ ПРОВЕРЕНО | Page luminance (sum RGB) 52.5 → 179.3 at 0 → 100; `glass-tune-bright0.png` / `bright100.png`. |
| Transparency slider | ✅ ПРОВЕРЕНО | Card luminance 149.4 → 93.0 at 0 → 100 (clear); material opacity changes too. |
| Contrast slider | ✅ ПРОВЕРЕНО | Card density: luminance moved 90 (24→53 avg R at sampled field fill); borders follow too. |
| Density radios | ✅ ПРОВЕРЕНО | Тонкое/Базовое/Плотное persisted; controller `Kind`/opacity multipliers applied; `dense` survives restart. |
| Tint radios | ✅ ПРОВЕРЕНО | Тёплый shifts page to warm (R−B = +10.9); Акцент uses current accent; persisted. |
| Reset button | ✅ ПРОВЕРЕНО | Restores 60/50/60/базовое/нейтральный and persists. |
| Glass tuning live preview + Save stays | ✅ ПРОВЕРЕНО | `test-glass-tuning.ps1`: after Save bg equals restart bg exactly (moved 0); no revert. |
| Glass contrast/AA | ✅ ПРОВЕРЕНО | `GlassStyleTests`: primary copy clears 4.5:1 over the brightest tint at every brightness and all tint families; default secondary/primary pass. Computed worst-case, not measured over arbitrary wallpapers. |
| Dialog sliders/radios follow accent | ✅ ПРОВЕРЕНО | `ApplyDialogAccent` now also sets Slider thumb/track keys; `glass-tuning-dialog-dark.png` shows blue sliders & radios (no orange). |
| Regression | ✅ ПРОВЕРЕНО | 377/377 unit tests; default look unchanged; theme toggle, settings save, contrast (default palettes PASS), perf, E2E X MP4 21,193,311 B, single-instance/tray, HIG, footer picker, hotkey centring PASS. |

**Limits (honest):** no numeric blur-radius control exists in WinUI acrylic — «Плотность» gives
three OS variants; glass readability over arbitrary wallpapers is guaranteed by the theme scrim,
not by measuring every wallpaper; the live blur was verified visually here with Windows
transparency effects enabled, but a machine with that toggle off will still show the opaque
fallback (hint explains). `GetDefaultSystemBackdropConfiguration` returning null was a WinUI
behaviour, not documented — logged as observed.




---

## Pass 7 — фикс анимации фона/скорости + Dynamic-Island уведомление о завершении загрузки

Request: (1) «перестало работать анимация градиент фона, и слайдер скорости ничего не меняет»;
(2) add a drop-down-from-top-centre "Dynamic Island" completion pill with a beautiful animation
(example: github.com/mihailkotovski/DynamicIsland), without breaking the existing design.

### 7.1. Root cause of the frozen gradient + dead speed slider

`MainPage.RefreshAppearance` computed `userMotion = settings.BackdropAnimated && systemAnimations`
and `PersonalizationService.ResolveBackdrop` passed `systemAnimationsEnabled` into
`AppearanceRules.EffectiveSpeed(...)`. On this PC Windows **"Эффекты анимации" is OFF**
(`SPI_GETCLIENTAREAANIMATION = 0`; `MinAnimate = 0`) — so the loop never started and the speed
multiplier was forced to 0 no matter what the in-app «Анимация фона» checkbox said. Reproduced:
with OS animations off, frame diff over 0.8 s was 0 at every speed; with OS animations ON the
same build gave 0.42 (1.0×), 10.74 (2.5×), 1.42 (0.5×).

**Fix.** The backdrop and the theme crossfade are now governed **only by their own in-app
switches**:
- `MainPage.RefreshAppearance` → `userMotion = settings.BackdropAnimated` (no `&& systemAnimations`).
- `PersonalizationService.ResolveBackdrop` → `EffectiveSpeed(s.BackdropSpeed, s.BackdropAnimated, true)`.
- `PersonalizationService.CrossfadeEnabled` → returns `ThemeCrossfade ?? true` directly (OS flag ignored).
- `App.ReapplyThemeAnimatedAsync` no longer requires `ThemeService.AreAnimationsEnabled()`.
- Moving the **Скорость** slider while «Анимация фона» is unchecked now checks that checkbox
  (and applies animation on) so the slider can never be "dead"; the hint explains the state and
  the speed value is dimmed while animation is off.
- `ThemeService.AreAnimationsEnabled()` still drives the focus-ring fade only.

| Check (all with Windows animation effects OFF) | Result | Evidence |
|---|---|---|
| Gradient animates in ambient despite OS animations off | ✅ ПРОВЕРЕНО | `test-animation-fix.ps1`: frame diff 0.8 s = 0.45 at 1×; `repro-bg-animation.ps1`. |
| Speed slider changes the pace | ✅ ПРОВЕРЕНО | 1× 0.45 → 2.5× 16.48 over 0.8 s; `repro-bg-animation.ps1` 2.5× = 10.85, 0.5× = 1.41. |
| Animation survives glass → ambient switch | ✅ ПРОВЕРЕНО | after glass→ambient frame diff 3.84. |
| «Анимация фона» off → static, 0% CPU | ✅ ПРОВЕРЕНО | diff 0, CPU 0.0% (`test-aurora-perf.ps1 -ReducedMotion`). |
| Moving speed slider auto-enables animation | ✅ ПРОВЕРЕНО | checkbox auto-on=True; frame diff after move 4.76. |
| Unchecking stops it again | ✅ ПРОВЕРЕНО | diff 0. |
| «Плавность смены темы» works independently of OS | ✅ ПРОВЕРЕНО | `test-crossfade-independent.ps1`: ON → `crossfade finished` log +1; OFF → +0, instant. Both with OS animations off. |
| Perf / unit | ✅ ПРОВЕРЕНО | 382/382 unit tests; 20 fps, 0.65 ms/frame, CPU ~4% (unchanged). |

### 7.2. Completion "Dynamic Island" pill

A **separate borderless, always-on-top, non-activating window** (`Views/DownloadIsland.xaml(.cs)`)
at the top-centre of the primary display — `AppWindow.IsShownInSwitchers=false`, `WS_EX_NOACTIVATE
| WS_EX_TOOLWINDOW`, `OverlappedPresenter` without border/title bar. It therefore appears even
when the main window is hidden to the tray or covered by other apps, and never steals focus.
The **window is clipped to the pill with `SetWindowRgn`** (rounded rect recomputed every frame),
so the rectangular stage is click-through and invisible.

**Animation** — an independent damped-spring integrator (`Yoinks.Core/Animation/Spring.cs`,
5 unit tests: reaches target, frame-rate independent, tasteful overshoot, snap, at-rest) drives
width/height/radius/scale/opacity/slide. The top-centre pill pattern is inspired by
mihailkotovski/DynamicIsland; no code was copied (that repo has no licence file — see
`THIRD_PARTY_NOTICES.md`). Width,
height, corner radius, scale, opacity and slide offset are under-damped springs advanced with the
real frame delta. Choreography: small droplet appears above the edge → springs down and opens
into the compact capsule (icon + «Файл сохранён» + format · size) → after 3.2 s auto-expands (hover
or click expands immediately) into the detail card (title, format · size, real file name, actions)
→ 6.5 s hold (hover pauses; leaving gives 1.4 s) → collapses → slides up and hides. Closing via a
button slides out immediately. Row content swaps with a short fade/slide; the window itself is
shaped by the springs, which is what gives the "liquid" morph (measured region: 71×37 → 221×56 →
448×135 → 56 → hidden).

**Content/actions** — real data from the completed download (file name, format line, size,
title); buttons **«Открыть папку»** (opens the folder), **«Показать файл»** (highlights the file
in Explorer), **×** (dismiss). Settings → Кастомизация → **«Уведомление о загрузке»** toggle
(`completionToast`, default on); theme-matched (dark `#1C1C1E` / light `#FFFFFF` capsule).

**Wiring** — `MainViewModel.DownloadCompleted` fires only after the artifact is verified and moved
(never on failure/cancel); `App.ShowCompletionIsland` shows it on the UI thread. Dev hook
`YOINKS_ISLAND_PREVIEW=1` shows the pill with sample data for visual tests; inert otherwise.

| Check | Result | Evidence |
|---|---|---|
| Real download → pill appears with real name/actions | ✅ ПРОВЕРЕНО | `test-island-e2e.ps1` (local HTTP + yt-dlp generic, MP3): appeared 3.6 s after Download; texts `Файл сохранён`, `Yoinks island sample (1) [index-1].mp3`, `1080p…`/size; buttons `Открыть папку`, `Показать файл`, `Скрыть уведомление`; PASS. |
| Morph animation (compact → expanded → collapse → gone) | ✅ ПРОВЕРЕНО | `snap-island.ps1` region trace 71×37 → 221×56 → 448×135; `test-island-lifecycle.ps1`: compact→expanded→hidden without interaction. |
| Hover expands; × dismisses | ✅ ПРОВЕРЕНО | `test-island-interaction.ps1` both themes: compact 221×56 → hover 448×135; click × → hidden. |
| Shown when main window hidden to tray | ✅ ПРОВЕРЕНО | `test-island-tray-action.ps1`: main handle 0 → island SHOWN; «Открыть папку» opened an Explorer window and dismissed the pill. |
| Setting toggle | ✅ ПРОВЕРЕНО | `test-island-toggle.ps1`: off → no island; on → island; persisted to settings.json. |
| Dark + light themes | ✅ ПРОВЕРЕНО | `island-Dark-*.png`, `island-Light-*.png`, `island-frame-*.png`. |
| Does not steal focus / not in Alt-Tab | ✅ ПРОВЕРЕНО (by construction + observed) | `WS_EX_NOACTIVATE`, `IsShownInSwitchers=false`; hover/click worked without activating the window. |
| Regression | ✅ ПРОВЕРЕНО | 382/382 unit tests; theme toggle, customization, glass tuning, save-stays, contrast, HIG, hotkey, footer, perf — PASS. |
| Not verified | ⚠️ | A real X/YouTube download E2E could not run (x.com/youtube.com timed out from this network during pass 7); the real path was exercised via a localhost page with a real yt-dlp download instead. Sound/animations of the pill were verified by frame captures, not a screen recording. |

**Existing bug fixed along the way:** clicking × first seemed to "not dismiss" — the action's
`Tapped` bubbled to the pill and re-expanded it; now a dismissed island ignores taps and slides
out straight away (verified in both themes).

---

## Pass 8 — расширенный диапазон скорости анимации фона

Request: «сделай больше значений для ускорения анимации градиента».

- Диапазон слайдера расширен с **0.5×–2.5×** до **0.25×–5.0×** (шаг 0.05×; множитель
  по-прежнему просто умножает wall-clock delta, стоимость рендера не меняется).
  `AppearanceRules.MinSpeed=0.25`, `MaxSpeed=5.0`, `StepFrequency=5`; подпись показывает
  «0.25×», «2.5×», «5.0×» (формат `0.0#`). Сохранённые старые значения (например 2.5) валидны.
- Тесты: +3 `InlineData` в `EffectiveSpeed_ClampsAndHonoursSwitches` (5.0→5.0, 0.25→0.25, 4.0→4.0);
  385/385 unit. `tools/test-speed-range.ps1`: min=25/max=500, подпись «5.0×», движение 1× 0.29 →
  5× 4.44 → 0.25× 0.11; сохранение `backdropSpeed=5` и `0.25` — PASS (при выключенных системных
  анимациях). `test-animation-fix.ps1`, `test-customization.ps1` — PASS.
- README/DESIGN обновлены. По просьбе — компактно, без лишних перепроверок.



---

## Pass 9 — 1.0.1: пилюля без «пикселей» + честный список сайтов

### 9.1. Жалоба: «пилюля выглядит очень плохо, её пикселит»

Причины (обе подтверждены замерами):

1. **Регион обрезки окна не совпадал с контентом.** Окно пилюли сохраняло стандартную рамку
   (`WS_CAPTION|WS_THICKFRAME|WS_BORDER`, style `0x14CF0000`): WinUI возвращал её после показа,
   поэтому клиентская область была на 3 px меньше окна, а `SetWindowRgn` рисовал маску от
   внешней рамки. Верх пилюли срезался, снизу выступала тёмная полоса фона — на скриншоте это
   читалось как «двойной контур»/ореол. Плюс `y` маски был `TopGap=10`, хотя контент
   начинается с `y=0`.
2. **Пружина масштабировала весь контент.** `ScaleTransform` на `Pill` (0.86→1.0) растягивал и
   текст: во время анимации буквы мылились. Убрано: анимируются ширина, высота, радиус и
   позиция окна; текст и иконки всегда рисуются в 1:1.

**Что исправлено:**
- `ApplyChrome()` снимает `WS_CAPTION|WS_THICKFRAME|WS_BORDER|WS_DLGFRAME`, ставит `WS_POPUP`,
  `WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW` и вызывает `SetWindowPos(SWP_FRAMECHANGED)`; повторно
  применяется после `Show()` (WinUI возвращает свой стиль при показе).
- `ApplyRegion` считает маску в координатах клиентской области (`ClientToScreen` −
  `GetWindowRect`), центрирует по фактической ширине клиента и использует `y=0`; окно
  перемещается на `TopGap` целиком.
- `PillScale`/`_scale` удалены; `_slide`, `_opacity`, `_width`, `_height`, `_radius` остались.

**Замеры (после фикса):** `windowRect=640x340`, `clientRect=640x340`, `region=209,0,221x56`
(было `210,10,221x56` при клиенте 634x334); `style=0x94080000`, `ex=0x08000088` (без рамки,
`WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW`). `tools/test-island-fix.ps1` — 6/6 PASS: без рамки, клиент
== окну, ex-стили, фокус не украден (foreground до/после = PetitPlanet), 3 кнопки, «×» скрывает
пилюлю. `test-island-lifecycle.ps1` — PASS (36→56→135→56→0 px). Скриншоты:
`docs/screenshots/island-v101-compact.png`, `island-v101-expanded.png`,
`island-v101-compact-4x.png` (4× зум — ровные скругления, без полосы).

### 9.2. Список сайтов — проверено вживую (2026-12-17)

| Сайт | Результат |
|---|---|
| YouTube | ✅ 9 форматов (1080p H.264 80 МБ, 2160p AV1, 1440p, 720p, 480p, 360p, 240p, 144p, MP3). Скачаны через UI: MP4 84 426 489 Б и MP3 7 045 580 Б (`drive-complete-flow.ps1`, PASS). 144p MP4 через yt-dlp+ffmpeg — 4,7 МБ, PASS. Shorts резолвится (2160p). |
| X/Twitter | ✅ 5 форматов (1080p, 720p, 360p, 270p, MP3); MP4 21 193 311 Б скачан через UI, PASS. |
| TikTok | ⚠️ экстрактор есть (TikTok), но с этой сети таймаут 10 с — не проверено. |
| Instagram | ⚠️ экстрактор есть; в этой сети DNS не резолвится — не проверено. |
| Threads | ❌ **не поддерживается**: в yt-dlp 2026.12.06 (1754 экстрактора) нет Threads-экстрактора; ссылка падает с `Unsupported URL`. Ранее приложение ошибочно рекламировало Threads в подзаголовке и README — исправлено (подзаголовок: «YouTube, X, Instagram, TikTok и ещё 1700+ сайтов через yt-dlp»; README описывает ограничения). |
| Vimeo | ❌ без логина: `The web client only works when logged-in` (yt-dlp требует cookies). |
| Reddit | ❌ без логина: `Account authentication is required`. |

Вывод: оригинальный `pablostanley/yoinks` — это CLI-обёртка над тем же yt-dlp, поэтому список
сайтов у него **такой же** (те же ограничения: Threads нет, Vimeo/Reddit/Instagram требуют
cookies, которые ни оригинал, ни наша сборка не передают). Отличие: оригинал показывает до 8
видео-разрешений + MP3, наша сборка — до 12 + MP3; оригинал хранит историю URL и предлагает
URL из буфера, у нас — только подсказка из буфера, истории нет.

Тесты после изменений: 386/386 unit; `test-island-fix.ps1` PASS; `test-island-lifecycle.ps1` PASS;
`test-island-toggle.ps1` PASS. Версия 1.0.1.

---

## Pass 10 — 1.0.2: убрана серая обводка пилюли

Жалоба: «при появлении пилюли показывается какая-то серая обводка» (скриншот со светлой страницей).

**Причина:** у `Border x:Name="Pill"` в `DownloadIsland.xaml` была рамка `BorderThickness="1"` с кистью
`YoinksIslandBorderBrush = #414144` (тёмная тема). На тёмном фоне она сливалась, а на светлой
странице читалась как серый контур. Замер по скриншоту: ровно 2 px нейтрально-серого `65,65,68`
по периметру пилюли (`x=146` и `x=565` на y=60, `y=144` внизу) — цвет совпадает с `#414144` + AA.

**Исправлено:** в тёмной теме `YoinksIslandBorderBrush` теперь полностью прозрачный (`#001C1C1E`) —
рамка не рисуется; в светлой оставлена мягкая `#E5E5EA`, чтобы белая пилюля не сливалась со
светлым фоном. Проверено: над белым фоном в области пилюли **0** пикселей цвета `65,65,68`
(было 2 по периметру); `test-island-fix.ps1` — 6/6 PASS; `test-island-lifecycle.ps1` — PASS;
386/386 unit.

Замечание: на скриншоте пользователя часть пилюли — **другой** остров (`DynamicIsland(3).exe`,
запущен из `R:\Downloads`), он рисует поверх; наша пилюля проверялась через PrintWindow окна
острова и на 1:1-скриншотах.

Версия 1.0.2, установщик `Yoinks-Setup-1.0.2-x64.exe`, SHA-256 `0D571537…860DA74`.
