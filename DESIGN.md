# Yoinks — Design System

Foundation: **[Apple-inspired precision editorial / retail system](design-foundation-apple.md)**
(the attached brief, copied into `docs/` unchanged). Yoinks adopts that brief's neutral triad,
single blue accent family, purposeful radius tiers, capsule/circle control language, border-led
containment, and typographic hierarchy — applied to a Windows desktop download utility.

Implementation lives in `Yoinks/Themes/Tokens.xaml` (geometry, type, spacing, radii),
`Light.xaml` / `Dark.xaml` (semantic colours) and `Controls.xaml` (component styles).

---

## 1. Direction

**Character.** quiet, exact, a little editorial — Apple.com's restraint in a small desktop tool.

**World.** pale neutral canvas → white border-led cards → compact controls. Capsules own the
action language; circles own icon controls and keycaps; cards carry continuous corners. Blue is
scarce and always means "act / selected / focus".

**Two goals in one system.** *Showcase calm* on the start screen (generous white space, a 32px
promo-scale title, no chrome noise) and *transaction density* in the format list (17px row titles,
14px metadata, 36px settings rows, sticky action).

**What we deliberately do not use.** glass / acrylic cards, glows, coloured drop shadows, a second
accent hue, decorative gradients on controls. Separation comes from tonal contrast, 1px field
outlines, 0.5px card outlines, and capsule shapes. The one atmospheric exception is the **ambient
backdrop**: a slow, saturated gradient veil behind the page (see §9) — cards stay opaque and carry
the same tonal system as before.

---

## 2. Colour

Neutral triad `#000000` / `#f5f5f7` / `#ffffff` + Near-Black Ink `#1d1d1f`. One blue family:
`#0071e3` for actions/focus, `#0066cc` for inline/quiet links, `#2997ff` on dark. The brief notes
that error/warning/success have no consistent palette in the source set; Yoinks keeps a minimal
functional set so error states remain legible (documented as an extension).

| Role | Light | Dark |
|---|---|---|
| Backdrop (ambient gradient core) | pastel dawn `#F5F5F7`→`#B8B7FF`→`#9FCAFF`→`#F7B4DD` | night `#1A0A52`→`#4A2BFF`→`#A22BFF`→`#FF2A9A`→`#FF5790` (saturated RGB stops, no white) |
| Copy directly on the backdrop | primary `#1D1D1F`, secondary `#3A3A3C`, link `#0057B8` | primary `#F5F5F7`, secondary `#E5E5EA`, link `#D2EDFF` |
| Readability scrim over the backdrop | white wash `#59..#E6F5F5F7` (top/bottom heavier) | night scrim `#33..#E6000000` (top/bottom heavier) |
| Page canvas (flat fallback / cards' surround) | `#F5F5F7` Pale Apple Gray | `#000000` Absolute Black |
| Card surface | `#FFFFFF` Pure White | `#272729` Graphite A |
| Field fill / outline | `#FFFFFF` / `#86868B` Mid Border Gray | `#1D1D1F` / `#424245` |
| Primary ink | `#1D1D1F` | `#F5F5F7` |
| Secondary ink | `#6E6E73` (4.66:1 on canvas) | `#A1A1A6` (7.1:1 on card, 8.2:1 on black) |
| Tertiary (placeholder / decorative icon only) | `#86868B` | `#86868B` |
| **Action blue** / hover / pressed | `#0071E3` / `#0077ED` / `#0068D4` | same |
| Link blue (quiet actions) | `#0066CC` | `#2997FF` |
| Focus ring | `#0071E3` | `#2997FF` (brighter on dark for visibility) |
| Soft border / divider | `#D2D2D7` | `#3A3A3C` |
| Row hover / selected tint | `#F5F5F7` / `#EAF3FE` | `#2F2F32` / `#1B3A5C` |
| Disabled capsule fill / label | `#E8E8ED` / `#59595E` (raised from `#6E6E73` for AA on the capsule) | `#2F2F32` / `#A1A1A6` |
| Functional success / warning / error | `#1F7A3A` / `#9A4A00` / `#C4001A` | `#30D158` / `#FF9F0A` / `#FF453A` |

White `#FFFFFF` on `#0071E3` measures 4.7:1 (AA). All real body/helper text meets AA in both themes
(**with the gradient backdrop**: light 4.70–11.51:1, dark 5.28–6.09:1 for copy on the aurora; the
worst-case local background under each text block is measured by `tools/check-aurora-contrast.ps1`;
flat cards are 4.66–15.46 / 6.96–19.29:1). The tertiary colour is used only for placeholders and
decorative icons, never for readable copy.

The backdrop's colour ramp is made of **saturated RGB stops with no white stop** — indigo, electric
blue-violet, purple, hot magenta, coral-rose. Bright areas are tone-mapped by normalising on the
max channel (hue preserved) so the shimmer never washes out to white. The scrim and both palettes
live in `Themes/Light.xaml` / `Themes/Dark.xaml` (`Aurora*` keys).

---

## 3. Typography

The brief names SF Pro Display / SF Pro Text with **Inter** as the freely available substitute for
text and Inter Tight for headings. SF Pro cannot be redistributed; **Inter** is installed on this
machine and its variable `opsz` axis covers both display and text roles. Headings use tight
tracking (`CharacterSpacing="-10"`, ≈ −0.01em).

| Role | Size / weight | Use in Yoinks |
|---|---|---|
| Promo Display | 32 / 600 | page title «Скачать видео или mp3» |
| Utility Heading | 24 / 600 | media title, «Файл сохранён», settings dialog title |
| Link/Action Heading | 21 / 600 | state headings (resolving, cancelled, failed) |
| Subhead | 19 / 600 | token available (compact section intro) |
| Body Emphasis | 17 / 600 | primary/secondary buttons, format row title, wordmark |
| Body Primary | 17 / 400 | empty-state explanation, field text |
| Control Label | 14 / 400–600 | helper/meta, section labels, quiet actions, compact buttons |
| Micro UI | 12 / 400 | footer hint, tool versions, progress meta |
| Legal/Meta | 11 / 400 | folder path, keycap numbers (brief: 10; 11 chosen for Windows readability) |
| Mono | 12 | technical values, paths — Cascadia Mono |

One interface family (Inter) + one mono partner. Weights: 400 and 600 only, so hierarchy comes
from size and colour, not from extra weights.

---

## 4. Shape, depth, spacing

**Radius tiers (from the brief):**

| Tier | Value | Used for |
|---|---|---|
| Field / compact control | 10px | link field, settings hotkey field |
| Card / panel | 18px | link card, format list, progress card, settings cards |
| Capsule | 24px on 48px controls | all action buttons, quiet links |
| Circle | 22px on 44px / 20px on 40px / 12px on 24px | bar icons, in-field paste, number keycaps |

Cards use Yoinks' continuous-corner (`SquircleCard`) outline. **Implementation note:** the squircle
outline is drawn with a 0.5px `SquirclePath` stroke. Raising it to 1px triggered a native WinUI
render failure in this app (black window / `LayoutCycleException` / `LimitedAccessFeatures` COM
error) — discovered by bisection. Stronger containment is therefore carried by the 1px `Border`
around the field and by the cards' white/graphite surface step; do not change the stroke to 1px
without re-testing the rendered build.

**Depth:** Level 0 ambient gradient backdrop; Level 1 border containment (`#86868b` fields,
`#d2d2d7` cards); dark mode uses graphite stepping (`#000` canvas → `#272729` cards → `#2F2F32`
hover/disabled). No Level 2 drop shadows, no decorative gradients on controls.

**Spacing:** 8px scaffolding; 16px between modules; 16px card padding; 14–20px utility intervals;
44px minimum hit target; 48px field/primary/row-actions. Content column capped at 720px, inset 16px,
centred — at 1300px buttons stay 688px wide; at 700px they fill the width.

**Motion:** see §9 — the backdrop shimmers slowly (ambient, no pointer coupling); controls respond
with fill/outline fades and the whole page crossfades on theme switch. Text and icon glyphs are
never scaled, translated or faded, so ClearType/subpixel rendering stays crisp at every frame.
All code-driven animation honours the OS "Animation effects" setting. Durations 120–350ms, nothing
blocks the UI thread, and no layout property (height, margin, grid row) is animated.

---

## 5. Components

- **Navigation bar** — full-bleed, square, page-coloured 48px strip with a 1px hairline; flush with
  the page so no wedges appear in the corners. Wordmark = download glyph + «Yoinks» (17/600, ink).
  Right: sun/moon theme toggle + settings gear, both 44px circular ink buttons, clearing the
  48px Tall caption cluster by 10px.
- **Theme toggle** — shows the mode it switches *to*: sun `E706` while dark, moon `E708` while
  light (glyphs verified in Segoe Fluent Icons / MDL2). One click flips the effective theme,
  persists Light/Dark and applies live; `Auto` remains in Settings.
- **Link card** — white/graphite 18px card, 16px padding. **Border-led field:** 48px, white /
  `#1d1d1f` fill, 1px `#86868b` / `#424245` outline, 10px radius; leading link glyph `E71B`
  (16px, secondary ink), centred text, trailing circular 40px paste button inside the field (no
  second frame). Focus is a 1.5px blue ring at the field's exact bounds, drawn as a sibling
  overlay so **all four edges are complete** (see §8). Below: the one filled primary capsule.
- **Primary action** — filled `#0071e3` capsule, white 17/600 label, 48px high, 24px side padding.
  Hover/press are a single neutral veil, not a second fill colour (opacity fades, cubic ease-out).
  Disabled swaps to a neutral capsule (`#E8E8ED` / `#2F2F32`) and a readable grey label — never
  white-on-pale or a look-alike of the field. **The accent and the neutral disabled fill are two
  sibling layers swapped by a state**, never a blue root with a grey overlay: that earlier shape
  let a thin blue "plate" peek out under the disabled capsule (user screenshot
  `docs/screenshots/user-report-button-blue-tail.png`). Verified: zero accent-blue pixels around
  the disabled button.
- **Secondary action** — white/graphite capsule with a soft 1px `#D2D2D7` / `#3A3A3C` outline and
  ink label; compact 32px variant in the settings dialog. On hover/press the fill **and** a
  brighter border ring fade in together, so the whole outline visibly "fills".
- **Hover/press fills everywhere** — capsules, circular icon buttons, quiet links, format rows and
  the footer folder all animate their tint layer (and the secondary border ring) over 120–180ms
  with cubic ease-out. The selected format row uses a separate `SelectionLayer` driven by
  `Controls/SelectionState.cs` + a `SelectionStates` visual-state group: selected fades the tint in
  over 200ms, unselected fades out over 160ms. Only fill/outline layers animate — the label and
  icon are never transformed.
- **Quiet action** — link-blue capsule text (`#0066CC` / `#2997FF`), transparent fill; used for
  «Вставить», «Отмена» in resolving, «Новая ссылка».
- **Clipboard hint** — plain row under the card (no surface, no border): link glyph + 14px
  secondary copy + quiet «Вставить» capsule; right edge aligned with the field's right edge.
- **Empty state** — 36px download mark, 21/600 title «Начните со ссылки», 17px secondary sentence;
  bootstrap card for missing yt-dlp lives inside it.
- **Formats** — media title 24/600 takes over as the page title once the task heading steps aside;
  14px secondary meta; 14/600 «Формат» label; 18px grouped card of 44px+ rows. Row: 24px circular
  number keycap (12px mono), 17/600 primary line, 14px secondary line, 18px blue check on the
  selected row; selected background `#EAF3FE` light / `#1B3A5C` dark; separators inset 16px.
- **Sticky download action** — pinned bar above the footer with hairline top, containing the one
  filled blue capsule «Скачать» (aligned to the field's 688px width). Always reachable, even at
  620px window height or with long format lists.
- **Progress** — 18px card, 20px padding, 21/600 media title, 32/600 percentage, 6px capsule bar,
  mono speed/ETA, secondary «Отмена».
- **Completed / Cancelled / Failed** — centred state blocks with icon, 24px result heading
  (21px for cancelled/failed), selectable mono path, and the same action hierarchy (blue capsule
  primary, bordered capsule secondary, link-blue quiet). Completed actions use the full 688px
  inner width, aligned with the form above.
- **Footer** — 1px hairline; 12px keyboard hint left; on the right the destination folder is a
  **clickable 44px capsule** (folder glyph + 11px mono path, hover fill, accessible name «Папка
  загрузки: … Нажмите, чтобы изменить»). Clicking it opens the native folder picker, saves the
  chosen folder and refreshes the path immediately (the same folder can still be changed in
  Settings). Full tooltip carries the unshortened path.
- **Dynamic titles & emoji** — media titles, status, error and path copy go through
  `Controls/EmojiText.cs` (attached property `controls:EmojiText.Text`): text is split into
  grapheme clusters and each run gets an explicit font — Inter for text, **Segoe UI Emoji** for
  emoji, Segoe UI Symbol for symbols, Segoe UI Variable for other scripts. This fixes titles with
  emoji/special characters that previously fell back to a monochrome/vertical glyph (the user's
  «НОВЫЙ» badge screenshot). Verified with `🆕 ✨ 🐋 ❤️ 👨‍👩‍👧‍👦 1️⃣` and Cyrillic/CJK: all render
  in colour/glyphs correctly (`docs/screenshots/` probe evidence was captured during the pass).
- **Settings dialog** — opens in the page palette: page-coloured 18px rounded dialog, Inter
  heading, white/graphite 18px cards, blue capsule «Сохранить», graphite capsule «Отмена».
  Sections: folder, theme radio group, tools list (yt-dlp / FFmpeg / ffprobe / Deno with version +
  32px «Обзор» capsules), system (hotkey field, tray checkbox). Radio/checkbox checked states are
  overridden from the Windows accent (could be orange) to `#0071E3` — the checked radio ring and
  fill are both blue; screenshot audit: 0 orange pixels. The hotkey field uses the same explicit
  centred template as the URL field: text ink gaps 14/15px light, 13/15px dark (was 8/23).
- **Application icon** — pale `#F5F5F7` rounded tile, soft `#D2D2D7` border, `#0071E3` download
  arrow and landing line (`tools/make-icon.ps1`).

---

## 6. Layout

```
toolbar (48, flush)
┌ content column: max 720, centered, 16px page inset ──────────────┐
│  [intro heading + subtitle]   ← only Empty / Clipboard / Resolving│
│  link card (field 48 + primary capsule 48, 16px padding)           │
│  clipboard hint (optional)                                         │
│  one state: empty / resolving / formats / progress / completed /   │
│             cancelled / failed                                     │
└────────────────────────────────────────────────────────────────────┘
sticky download bar (only FormatsReady) — hairline top, accent capsule
footer — hairline top, hint + destination folder
```

The intro heading steps aside when results appear; the media/result heading becomes the title,
so there are never two large titles at once. The viewport at 900×760 shows the whole empty state
plus the footer; at 700 and 1300 the column simply centres or fills.

---

## 6a. Personalisation — Settings → «Кастомизация»

The settings dialog is split into two tabs: **«Общие»** (all shipped settings: folder, theme,
tools, hotkey, tray) and **«Кастомизация»** (appearance). Both keep the same dialog size; the
selected tab is an accent-filled capsule, the other a bordered one. Changes on the customisation
tab are **previewed live** on the page and the backdrop; the settings file is written only on
«Сохранить», and «Отмена» (or Esc / the dialog close button) restores the previous appearance and
leaves the file untouched (`tools/showcase-customization.ps1` verifies the revert).

**Accent colour** (`YoinksAccent*`, `YoinksLinkBrush`, `YoinksAuroraLinkBrush`,
`YoinksFocusRingBrush`, `YoinksFieldBorderFocusBrush`, `YoinksProgressFillBrush`;
`Yoinks.Core/Appearance/AccentScheme.cs`).
- 8 preset swatches: Синий `#0071E3` (default), Фиолетовый `#7C4DFF`, Розовый `#E8378A`,
  Коралловый `#F0563C`, Оранжевый `#E88400`, Изумрудный `#10A36A`, Бирюзовый `#009FB7`,
  Графит `#3B3B40`. A custom `#RRGGBB` can be typed (validated; «Применить») and appears as an
  extra swatch. The exact picked colour becomes the action fill.
- **«Из фона»** (dynamic accent) — the accent is derived from the current backdrop palette's vivid
  mid stop, contrast-adjusted for the theme. It follows theme changes and palette changes; in
  dark the label stays white, in light the fill is deepened until it clears AA on the page.
- Every preset / palette / theme combination is checked: the label on the primary fill (and its
  hover/pressed variants) and quiet links on the page both clear **4.5:1**
  (`AppearanceTests.AllPresetsAndPalettes_KeepLinksAndLabelsReadable`,
  `AllDynamicAccents_KeepLinksReadable`). Where a label would fail, the label flips to near-black
  instead of changing the user's colour (`AccentScheme.OnAccent`); hover/pressed variants fall
  back to the base accent if they would drop the label below AA.
- The brushes are mutable application-scope `SolidColorBrush` resources declared in `App.xaml`;
  `PersonalizationService.ApplyAccent` changes their `Color` so all `{ThemeResource ...}` users
  (page, dialog, progress bar, focus ring, selected-row check) update at once. With no
  customisation the theme's shipped defaults are restored.

**Backdrop** (`BackdropPalettes.cs`, `AuroraBackground.xaml.cs`, `PersonalizationService`).
- **Палитра** — 5 gradients, each 5 RGB stops: **Фиалка** (default violet→blue→purple→magenta→
  rose), **Океан** (indigo→blue→cyan), **Сияние** (emerald→teal→blue→violet), **Закат**
  (orange→coral→pink→purple), **Графит** (graphite→steel→silver). Light theme has a pastel dawn
  variant of each. Contrast on all palettes: dark ≥4.52:1, light ≥4.89:1 for copy on the
  gradient (`check-aurora-contrast.ps1 -Palette …`). The native renderer stays the same; only the
  five stop uniforms + theme luminance profile change.
- **Скорость** — slider 0.25×–5.0×, шаг 0.05× (default 1.0×; пасс 8 расширил диапазон с 0.5–2.5×). It multiplies the wall-clock delta fed to the
  shader time, so the renderer itself is untouched and cost is identical. Verified: frame
  movement over 0.5 s is 0.63 at 1.0×, 6.34 at 2.5×, 0 with animation off
  (`tools/test-backdrop-speed.ps1`).
- **Анимация фона** — checkbox. Off → the loop stops and a still gradient frame remains (0.0%
  CPU). **It is the only control for the gradient's motion** — the Windows "Эффекты анимации"
  setting no longer gates it. (Pass 7 bug: the loop was tied to `UISettings.AnimationsEnabled`;
  on this PC that OS toggle is off, so the gradient froze and the speed slider looked dead while
  the in-app checkbox was on. Fixed: the backdrop reads only `BackdropAnimated`; moving the
  speed slider while the checkbox is off switches the animation on.)
- **Плавность смены темы** — checkbox: whether the theme switch uses the 280 ms crossfade.
  Default on; **not** gated by the OS animation setting either (same bug/fix as above).
- **Режим фона** — 3 radios:
  - **Градиент** — the native animated gradient (default).
  - **Жидкое стекло** — the system acrylic material, now **tunable** (see below): the window is
    transparent, `TunableAcrylicBackdrop` (a custom `SystemBackdrop` over `DesktopAcrylicController`)
    draws the blurred material, cards/fields are translucent and a theme-tinted scrim keeps copy
    readable. **Windows only renders acrylic when "Эффекты прозрачности" is enabled** (Settings →
    Personalisation → Colours); with that OS toggle off, Windows forces acrylic opaque and glass
    appears as a flat panel — the UI hint says so.
  - **Сплошной** — flat theme canvas (`#F5F5F7` / `#000000`), no gradient, no animation.

### 6b. Жидкое стекло — настройка

Inside «Жидкое стекло» mode the customisation tab shows a **«Настройка стекла»** panel. The
built-in `DesktopAcrylicBackdrop` exposes no tint/opacity controls, so the app uses its own
`Controls/TunableAcrylicBackdrop.cs` (`SystemBackdrop` + public `DesktopAcrylicController`):
`TintColor`, `TintOpacity`, `LuminosityOpacity`, `Kind` (Thin/Base/Dense) and `FallbackColor`.
`GlassStyleRules` (`Yoinks.Core/Appearance/GlassStyle.cs`) maps the sliders to those values (pure
logic, 28 unit tests).

| Control | What it changes | Range / default | Measured |
|---|---|---|---|
| **Яркость** | acrylic tint colour (near-black → medium slate in dark; soft grey → white in light), scrim alpha and the fallback brush | 0–100 %, default **60** | page luminance sum RGB 52.5 → 179.3 at 0 → 100 |
| **Прозрачность** | material `TintOpacity` + `LuminosityOpacity`, card/field/hover/selection alphas | 0–100 %, default 50 | card luminance 149.4 → 93.0 at 0 → 100; live result is visibly clearer |
| **Контраст** | card/field base colour and alpha, hover/selection, divider and field-border alpha | 0–100 %, default 60 | card luminance moved 90 (sum RGB) between 0 and 100 |
| **Плотность материала** | acrylic variant: Тонкое / Базовое / Плотное → Thin/Base; Base/Dense multiplier | default Базовое | `Kind=Base` in log, tint/luminosity opacity change with variant |
| **Оттенок стекла** | tint family: Нейтральный / Акцент (current accent colour) / Тёплый / Холодный | default Нейтральный | warm shifts page R−B to +10.9 |
| **Сбросить настройки стекла** | back to 60 / 50 / 60 / base / neutral | — | persisted values match defaults |

- **Blur radius**: Windows does not expose a numeric radius for acrylic — the «Плотность» variant
  is the OS-level control; the panel text says so explicitly. Everything else (tint, clarity,
  contrast, hue) is tuned live.
- **Readability**: primary, secondary and link copy on the glass was checked with the unit test
  `PrimaryCopy_StaysReadable_OnTheBrightestTint_AtEveryBrightness` across all tint modes and the
  worst-case bright accent; `ApplySurfaces` also picks the ink colour (dark/light) from the
  effective glass luminance after the scrim. Default glass passes AA.
- **First-pass bug fixed**: the earlier `TunableAcrylicBackdrop` returned a null configuration
  because `GetDefaultSystemBackdropConfiguration()` returns null for custom `SystemBackdrop` in
  this WinUI build; the backdrop is now constructed with `new SystemBackdropConfiguration()` and
  the controller attaches (`state=Active`, `attached=True`). Verified on this machine with
  Windows transparency enabled: live screen pixel at the page edge is `36,35,44` (brighter than
  the old near-black `15,9,18`) — the window is a real blurred glass pane.
- **Defaults**: brightening the first pass: dark tint `#4A4657` at 55% tint / 53% luminosity with
  a lighter scrim, replacing the previous near-black glass.

**Glass details.** `MainWindow.ApplyBackdrop` installs the custom `TunableAcrylicBackdrop`
(`DesktopAcrylicController`) for glass and keeps `MicaBackdrop` in ambient/solid (covered by the
opaque page). `MainPage.RefreshAppearance` makes the page root transparent in glass, shows
`GlassScrim` with the slider-derived tint/alpha and lets the acrylic show through;
`PersonalizationService.ApplySurfaces` sets the contrast-tuned translucent surface/field/hover/
selection brushes and the glass-tuned dividers/borders. Slider changes call
`TunableAcrylicBackdrop.Update(style)` on the live controller, so brightening/contrast changes
are immediate without recreating the material. `NativeMethods.EnableAcrylicBlur` (DWM
`ACCENT_ENABLE_ACRYLICBLURBEHIND`) stays in the codebase, but WinUI 3's swapchain paints over it,
so the shipped path is `TunableAcrylicBackdrop`.

**Result (glass tuning).** `tools/test-glass-tuning.ps1` drives the panel through UI Automation
and measures real screen captures: brightness, transparency, contrast, warm tint, persistence,
survival across restart, controller attach (`state=Active`) and reset — all PASS.
`tools/showcase-glass-tuning.ps1` captures the panel and the dark/light glass pages.

**Result.** `tools/test-customization.ps1` drives the tab through UI Automation and checks:
accent preset applies live (selected tab RGB `161,7,128,1,255`), palette changes the backdrop
pixels live (moved 52 units), glass mode live (neutral dark, gradient off), settings persist and
survive restart, dynamic accent toggles and persists with speed 2.5×. `tools/showcase-customization.ps1`
captures all palettes, custom violet accent and dynamic accents, and verifies Cancel reverts the
preview (backdrop moved 53 units on preview, back within 6 after Cancel; settings untouched).
`tools/test-custom-save-stays.ps1` is the targeted regression for the Save bug below.

**Save/Cancel state machine (bug fixed in pass 5 follow-up).** The dialog applies edits live via
`SettingsService.Preview(draft)` (in-memory only) and remembers `_liveBaseline` = the settings at
open. On success `SaveDraftAsync` writes to disk and sets `_saved = true`; on close,
`ApplySavedSettings` runs only then and only for changed fields (compared against
`_liveBaseline`, **not** `_settings.Current`, which preview had already overwritten), and the
`finally` block restores `_liveBaseline` **only when `!_saved`**. The initial implementation
checked "`_beforeSave is null`" in `finally` — but `ApplySavedSettings` nulls `_beforeSave` on
success, so every successful Save was treated as Cancel and the screen reverted to the old
appearance until restart. Verified: after Save, primary button RGB changes blue `0,113,226` →
violet `124,77,254` and the Ocean backdrop stays; after Cancel, the backdrop returns to the
previous value and the file is untouched.

---

## 7. Settings dialog — why it used to be slow, and what changed

**Symptom.** The gear took ~1.4s before the dialog appeared, and **saving** from Settings then
froze the dialog for ~2.8s and left the gear unresponsive for a long time afterwards.

**Root cause (measured with app-side timestamps).**
1. Open: `ShowSettingsAsync` awaited `RefreshToolStatusAsync()` *before* `ContentDialog.ShowAsync()`.
   That launched four version probes and waited for all of them (`request received` 02:54:36.199 →
   `Opened` 02:54:37.615 = **1.40s**; dialog construction was ~12ms).
2. Save: `SaveDraftAsync` applied the theme, re-applied the hotkey and `ReloadSettings()`, then
   fired `RefreshToolStatusAsync()` at the end. `LocateAllAsync`/`LocateAsync` start processes
   **synchronously** (the first blocking part is ~1.4s, even if awaited) and the save path ran them
   on the UI thread. Logs: save clicked 04:20:48.733 → theme applied 18ms → `ReloadSettings took
   1374 ms` → save handler finished **2786 ms** → `ShowAsync returned` 202ms later; the next gear
   click arrived 2.3s later. A first attempt that merely moved the probe "after Save" still left
   `RefreshToolStatusAsync()` blocking the save handler for another ~1.4s.

**Fix (final).**
1. The dialog renders tool rows from `MainViewModel.ToolSnapshot` (already-discovered data) and
   starts the background re-probe in `Opened`; each row updates independently and a newer run
   cancels the older one (`CancellationTokenSource`). Picking a tool file probes that row in the
   background.
2. `SaveDraftAsync` now **only validates + writes settings** and remembers `(before, after)`.
   After `await ShowAsync()` returns (the dialog is already hidden), `ApplySavedSettings()` runs on
   the main page and only for values that changed: theme → `ReapplyThemeAnimatedAsync()`
   (crossfade, §9); hotkey → `ReapplyHotkey()`; folder/tray → `ReloadSettings()`; tool paths →
   `RefreshToolsAsync()`. Nothing theme-related happens while the dialog is still in the tree.
3. `MainViewModel.RefreshToolsAsync` and the dialog's per-row probes run `Locate*Async` on the
   thread pool (`Task.Run`), so process discovery never freezes the UI thread again.
4. The dialog content was compacted (36px tool rows / 32px capsules, 8px section spacing) so all
   four sections fit inside the 440px scroll viewport at 900×760. The dialog background/border/radius,
   Inter heading, buttons and selection controls use the Yoinks palette instead of the OS
   accent/background.
5. `ToolLocator` takes `Func<ToolKind, string?>` saved paths; `App.BuildServices` reads
   `Settings.Current.YtDlpPath/FfmpegPath/FfprobePath/DenoPath`; changing a path in Settings and
   saving re-discovers tools off-thread, and the config actually takes effect (previously
   `savedPath: () => null` ignored it). The dialog's own probes use the *draft* paths.

**Result (final build, app logs).**
- open click→Opened: **7–50 ms**, average **21–30 ms** (was ~1,400 ms, ~50–65× faster). UIA
  observation adds overhead and is reported separately; `tools/test-settings-timing.ps1`.
- Save: handler **7 ms** (was 2,786 ms); dialog hidden in ~190–200 ms after the click; theme applied
  ~10–14 ms after that; crossfade snapshot 14–28 ms, applied 10–14 ms, fade finished ~330–350 ms
  after the click. Logs: `tools/test-settings-save.ps1`.
- Gear after save: physical click → `Settings: request received` in **~250 ms** (was seconds).
  `tools/test-gear-response.ps1` measures a real mouse click (via `mouse_event`) plus a UIA lookup
  (8 ms) for comparison.

---

## 8. Focus outline — the "crooked" border

The first cut drew the blue focus ring **inside** the `TextBox` template. With the new 1px field
outline, the parent `Border`'s content area is 46px high while the `TextBox` is 48px, so its
bottom focus line fell outside the clip: the ring showed top + sides only (open bottom). The
user's screenshot showed exactly that.

The ring is now a sibling overlay of the field `Border` with the **same 48px bounds and 10px
radius**, drawn above the field and shown on `GotFocus` / hidden on `LostFocus`. Verified: blue
rows at y=149–150 (top) and y=195–196 (bottom), sides at x=107/792 — a closed four-sided outline.
Text ink was also nudged up 1px via `Padding="48,0,48,2"` to compensate Inter's line-box metrics
(measured ink delta ≤1px). `UseSystemFocusVisuals` is off on the field so no rectangular system
ring is drawn behind the rounded one; all buttons keep platform focus visuals.

---

## 9. Motion & the ambient gradient backdrop

### 9.1 Principles

- **Glyphs are never animated.** An early pass scaled/faded text and icons (state entrance slides,
  press-scale, theme-glyph pop, pressed-content opacity). That briefly drops subpixel/ClearType
  quality, which the user saw as "low-resolution icons that snap crisp afterwards". All of those
  were removed. What animates now: **fill/outline layers**, the **focus ring**, the **theme
  crossfade** (a snapshot of the old frame), and the **backdrop**.
- **State changes are instant** (Empty → Resolving → Formats → Progress → Completed …): the new
  state appears at full quality in the next frame, no fade/slide. The only feedback is the button
  fill and the backdrop.
- **Reduced motion**: on the backdrop the only authority is the in-app «Анимация фона` switch
  (the OS "Эффекты анимации" toggle used to gate it too; that made both the gradient and the
  speed slider dead on PCs with Windows animations off — pass 7 removed the OS gating).
  `ThemeService.AreAnimationsEnabled()` still drives the focus-ring fade. With «Анимация фона»
  off the backdrop is a still gradient (verified: 0 frame difference over 1.2s, 0.0% CPU);
  with «Плавность смены темы» off the theme switches instantly (verified:
  `test-crossfade-independent.ps1`; it passes with OS animations OFF, proving the gating is gone).
  The crossfade's "snapshot cannot be captured" fallback stays instant.

### 9.2 Ambient gradient backdrop

`Controls/AuroraBackground.xaml(.cs)` sits behind every page row; the toolbar and footer are
transparent, cards stay opaque. It is a **slow shimmering gradient**, not a picture, not a blur of
circles and not a WebView/WebGL layer.

- **Renderer** — native Rust cdylib `native/yoinks-backdrop` (C ABI, loaded with
  `NativeLibrary`/`BackdropNative.cs`). It fills a 240×203 BGRA8 frame with four soft colour ribbons
  (bands along rotated axes — “big blurred gradient bands”, computed as smoothstep ramps, not
  rendered spheres with blur) whose centres orbit on slow Lissajous paths, plus a drifting
  five-stop colour ramp and a vignette. Per pixel: a few multiply-adds and smoothstep ramps — **no
  noise/fbm, no per-pixel trig, no pointer input**. `tools/build-native.ps1` rebuilds/copies the
  DLL; the managed side falls back to a static XAML `AuroraFallbackBrush` if the DLL is missing.
- **Transport** — the frame is copied into a reused `WriteableBitmap` (no per-frame allocations) and
  stretched to the window by the XAML compositor (GPU). Rendering at a fixed small size makes cost
  independent of window size. A 20 fps `DispatcherQueueTimer` only advances `_time` and calls
  `RenderFrame`; wall-clock delta keeps the pace constant even if a frame is late.
- **Measured cost (final build, this machine)** — native render **~0.65 ms** per frame
  (240×203), **19.9 fps**, process CPU **3.8% of one core** while visible and active. Previous
  per-pixel SkSL (SkiaSharp) at 240×203 was 3.0 ms in a micro-benchmark and ~12 ms in-app; the
  app also shipped 11 MB `libSkiaSharp.dll` + ~148 MB of PDBs, now removed. With reduced motion:
  **0.0% CPU**, still frame. `tools/test-aurora-perf.ps1` (`YOINKS_AURORA_DIAG=1` diagnostics
  report render-avg/fps to `%TEMP%\yoinks-aurora-perf.txt`).
- **Motion** — ribbon orbits at 0.18 rad/s (~2.1× the first pace, ~1.4× the previous 0.125),
  colour ramp drift 0.115 rad/s; overall loop periods ~20–50 s. Loop paused while the window is
  deactivated (`MainWindow.Activated` → `SetAuroraActive`) and when «Анимация фона» is off. No
  pointer coupling; the Windows animation-effects toggle does not gate it.
- **Palette** — saturated RGB stops, no white stop (dark: indigo `#1A0A52` → electric blue-violet
  `#4A2BFF` → vivid purple `#A22BFF` → hot magenta `#FF269A` → coral-rose `#FF5790`; light:
  pale lavender → periwinkle → violet → rose → peach). A hue-preserving tone map (normalise on the
  max channel, tiny neutral term only above 1.0) keeps highlights chromatic. A theme-aware scrim
  (`AuroraScrimBrush`) sits above the image and guarantees contrast for copy on the backdrop
  (measured local worst-case: dark ≥5.28:1, light ≥4.70:1; `tools/check-aurora-contrast.ps1`).
- **Port verification (rust-anything-style golden diff)** — the previous SkSL shader was saved
  verbatim (`tools/backdrop-verify/sksl-original.txt`); the Rust port is compared against it on
  the same inputs (2 themes × 7 times, 240×203): **0 mismatched cases, worst max diff 1 LSB,
  mean 0.195** over 2,046,240 channel values (`docs/backdrop-port/REPORT.md`). The Rust renderer
  is **3.2× faster** than Skia in the same micro-benchmark (0.93 ms vs 3.03 ms at 240×203).
  Dither is deterministic ±0.45 LSB ordered dithering to avoid 8-bit banding.

### 9.3 Motion table

| Moment | Behaviour | Duration / ease |
|---|---|---|
| First paint | content appears at full quality (no slide/fade) | — |
| State change | new state at full quality; buttons fade fill | — |
| Backdrop | slow orchid/rose/violet gradient shimmer; pauses when window is inactive or «Анимация фона» is off (OS animation setting no longer gates it) | loop ~20–50 s; 20 fps |
| Capsule hover | fill veil 0→0.12 (primary) / hover layer 0→1 (secondary, quiet, icon, row) | 160–180 ms, cubic ease-out |
| Capsule press | stronger fill (primary 0.22, quiet 0.13, row 0.14); secondary also fills its outline ring | 120–140 ms |
| Secondary hover | fill layer + brighter border ring fade in together (the whole outline "fills") | 180 ms |
| Format row selection | `SelectionLayer` tint opacity 0↔1 (`SelectionState.IsSelected` → `SelectionStates` VSM) | 200 ms in / 160 ms out, cubic ease-out |
| Footer folder | same hover-fill capsule as quiet actions, 44px | 160 ms |
| Focus outline on the link field | fades in on focus, out on blur (closed 4-sided ring, §8) | 140 ms in / 170 ms out |
| Theme switch (toggle or Settings Save) | old appearance frozen as a `RenderTargetBitmap` veil over the page → theme flips once underneath → veil fades out. No glyph is transformed. Fallback: instant switch when «Плавность смены темы» is off / capture fails; a second click during a fade applies instantly. | snapshot 14–28 ms, fade 280 ms (measured 328–350 ms total), cubic ease-in-out |
| **Completion pill** (Dynamic Island, separate topmost window) | droplet slides down from the edge → compact capsule (icon + «Файл сохранён» + format · size) → auto-expands / expands on hover or click into a detail card (title, meta, file name, 3 buttons) → auto-collapses → slides up and hides. Width, height, corner radius, opacity and slide offset are under-damped springs (closed-form `Spring`); the window is clipped with `SetWindowRgn` to the current rounded rect every frame. The content itself is **never scaled or transformed** — text stays 1:1 crisp; the window is borderless (`WS_POPUP`, no caption/thick frame) and the mask is computed from the client-area origin so it matches the pill exactly. | enter ≈0.5 s; hold compact 3.2 s; expanded 6.5 s (hover keeps it open, leaving gives 1.4 s); collapse then slide-out 0.5 s; buttons: instantly slide out |
| Settings dialog | platform ContentDialog open; tool rows fill in after opening | app log: Opened ≤50 ms; save handler 7 ms |
| Opened | system metric; constant 48px caption height | — |

**Optimisation notes.**
- The crossfade costs one `RenderTargetBitmap.RenderAsync(page)` (14–28 ms) and a 280 ms opacity
  animation on a single overlay `Image`; the overlay is removed afterwards and is not hit-testable.
- No layout property is animated; fades touch `Opacity` only. Button press feedback is a
  pure fill change (no `ScaleTransform`/`RenderTransform` at all in control templates now).
- `MainPage` checks `ThemeService.AreAnimationsEnabled()` for the focus fade; the backdrop loop
  and the theme crossfade are controlled only by their in-app checkboxes; theme crossfade is
  skipped when «Плавность смены темы» is off.
- Measured with the in-app switch off: backdrop frames identical (0), CPU 0.0%; theme toggle swaps
  instantly (no veil, see `test-aurora-perf.ps1 -ReducedMotion` and
  `test-crossfade-independent.ps1`).

---

## 10. Measured audit (final build)

All personalisation rules live in `Yoinks.Core/Appearance` (pure logic, unit-tested). The
defaults are unchanged: Apple blue accent, «Фиалка» gradient, 1× speed, animation on, theme
crossfade on, ambient style.

```
backdrop: native Rust renderer .......... PASS  0.65–0.70 ms/frame (240×203), 19.8–20 fps, CPU 3.5–3.8% of one core
backdrop: golden port vs SkSL original ... PASS  0 mismatches / 14 cases; worst max diff 1 LSB
backdrop: reduced motion ................. PASS  in-app «Анимация фона» off → frozen frame (diff 0), CPU 0.0%
backdrop: OS animation setting ignored ... PASS  with Windows animation effects OFF: diff 0.45 at 1×, 16.48 at 2.5×, animation survives glass→ambient
backdrop: 5 palettes contrast ............ PASS  dark ≥4.52:1, light ≥4.89:1 worst-case local bg under text
backdrop: speed slider ................... PASS  0.63 (1.0×) → 6.34 (2.5×) frame diff / 0.5 s; off → 0; OS animations OFF: 0.45 → 16.48
completion island: real download ........ PASS  localhost + yt-dlp MP3; pill appeared 3.6 s after Download with real file name + actions
completion island: morph ................. PASS  region 71×37 → 221×56 → 448×135 → 56 → hidden; auto-expand/collapse + hover + × dismiss in both themes
completion island: tray + action ......... PASS  shown while main window hidden to tray; «Открыть папку» opened Explorer and dismissed the pill
completion island: toggle ................ PASS  completionToast=false → no pill; true → shown; persisted
theme crossfade toggle independent ....... PASS  crossfade ON → finished log +1; OFF → +0; both with OS animations OFF
personalisation: accent presets live ..... PASS  violet preset → selected tab RGB 161,7,128,1,255; applied to buttons/links/focus
personalisation: dynamic accent .......... PASS  follows palette (sunset → orange accent) and theme; readable labels (AA)
personalisation: all presets × palettes .. PASS  label and quiet-link contrast ≥4.5:1 for every combination (349 unit tests)
personalisation: live preview + Cancel ... PASS  preview moved backdrop 52.8; Cancel restored within 5.7; settings untouched
personalisation: Save keeps appearance ... PASS  post-save button RGB 124,77,254 (violet, was 0,113,226); Ocean bg stays; glass stays; bug fixed (was reverting until restart)
personalisation: persisted / restart ..... PASS  accent, palette, style, speed survive restart
personalisation: glass mode .............. PASS  applied (DesktopAcrylicBackdrop, translucent cards); real blur requires OS Transparency effects — off on this machine, so blur unverified here
contrast on the gradient backdrop ........ PASS  dark ≥5.28:1, light ≥4.70:1 (worst-case local bg under text)
theme switch crossfade ................... PASS  snapshot 14–28 ms; applied 10–14 ms; finished 328–350 ms
theme toggle (sun E706 / moon E708) ...... PASS  dark ↔ light; label flips; persisted; second click returns
settings open, click → Opened ............ PASS  7–50 ms, avg 21–30 ms (was ~1,400 ms)
settings Save ............................ PASS  handler 7 ms (was 2,786 ms); dialog hidden ~190–200 ms; gear opens ~250 ms after physical click
hotkey field text centring ............... PASS  gaps 14/15 px light, 13/15 px dark (was 8/23)
settings dialog radio ring ............... PASS  0 orange pixels; blue ring `#0071E3`
footer folder is clickable ............... PASS  44px button, name «Папка загрузки: …», opens native picker
glyph quality ............................ PASS  no transforms/opacity on text or icons; emoji via Segoe UI Emoji
dynamic titles with emoji ................ PASS  EmojiText runs; 🆕 ✨ 🐋 ❤️ 👨‍👩‍👧‍👦 1️⃣ colour/mono correct
tray icon ................................ PASS  custom HICON loaded (`tray=True`), no fallback to stock icon
single instance (second launch) .......... PASS  second process exits; primary shown/restored & foreground (hidden-to-tray and minimized)
focus ring complete on all 4 sides ....... PASS  accent pixels on field border 344; closed outline
field text centring (URL) ................ PASS  UIA H Δ0.0 / V Δ1.0; ink Δ1px
44pt minimum controls .................... PASS  (all app buttons 44–48; dialog compact 32–36)
one hue family ........................... PASS  light hue band 210–240°; dark gradient adds violet/magenta bands by design
700 / 900 / 1300 widths .................. PASS  column fills, capped at 720, centred; inner width 688
820×620 formats .......................... PASS  sticky «Скачать» visible above the footer; list scrolls
E2E X/Twitter ............................ PASS  MP4 h264+aac 21,193,311 B; MP3 format_name=mp3
unit tests ............................... PASS  282 / 282
HIG audit light / dark ................... PASS
single instance / error paths ............ PASS
ZIP self-contained launch ................ PASS  (final archive re-checked after cleanup)
```

**Network note:** YouTube answers this network with a bot-check ("Sign in to confirm you're not a
bot") during this session. The UI flow was therefore verified end-to-end on X/Twitter; the
bot-check is a network/cookie condition, not a UI regression.


