namespace Yoinks.Views;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Yoinks.Core.Appearance;
using Yoinks.Core.Diagnostics;
using Yoinks.Core.Models;
using Yoinks.Core.Settings;
using Yoinks.Core.Tools;
using Yoinks.Services;

/// <summary>
/// Settings surface. Edits a working copy and only writes to disk when the user confirms.
///
/// Opening is deliberately non-blocking: the dialog is shown immediately with the last known
/// tool snapshot, then tool versions are re-probed in the background and each row updates as
/// soon as its probe returns. (Probing four version commands used to delay the dialog by ~1.4s.)
/// </summary>
public sealed partial class SettingsDialog : ContentDialog
{
    private readonly SettingsService _settings;
    private readonly ILog _log;
    private readonly Func<IntPtr> _hwndProvider;
    private readonly App _app;
    private AppSettings _draft;
    private AppSettings? _beforeSave;
    private AppSettings? _savedDraft;
    private CancellationTokenSource? _probeCts;
    private bool _loadingCustomization;
    private bool _customTabActive;
    private string? _customSavedHex;
    private bool _customSavedDynamic;

    /// <summary>Live-preview overrides: while the dialog is open, settings.Current is the draft so
    /// the page and backdrop react immediately. Cancel restores the snapshot.</summary>
    private AppSettings? _liveBaseline;

    /// <summary>
    /// True once the primary button saved successfully. The finally-block in ShowSettingsAsync
    /// uses it to tell "closed without saving" (restore _liveBaseline) from "saved" (keep the
    /// saved draft). Previously it checked _beforeSave is null — but ApplySavedSettings() nulls
    /// _beforeSave on success, so every successful Save was treated as Cancel and visually
    /// reverted to the old appearance until the next restart.
    /// </summary>
    private bool _saved;

    public SettingsDialog(SettingsService settings, ILog log, Func<IntPtr> hwndProvider, App app)
    {
        _settings = settings;
        _log = log;
        _hwndProvider = hwndProvider;
        _app = app;
        _draft = settings.Current;

        InitializeComponent();

        // Slider range is set here rather than in XAML: setting Minimum/Maximum in markup on the
        // stock WinUI Slider threw "Failed to assign to property RangeBase.Minimum" in this app.
        // Guarded: setting Value fires ValueChanged, which must not be treated as a user edit
        // before the draft has been loaded (it would reset the saved speed to 1.0).
        _loadingCustomization = true;
        try
        {
            BackdropSpeedSlider.Minimum = AppearanceRules.MinSpeed * 100;
            BackdropSpeedSlider.Maximum = AppearanceRules.MaxSpeed * 100;
            BackdropSpeedSlider.Value = 100;

            // Glass sliders: 0..100 percentages, range set here for the same reason.
            foreach (var slider in new[] { GlassBrightnessSlider, GlassTransparencySlider, GlassContrastSlider })
            {
                slider.Minimum = 0;
                slider.Maximum = 100;
                slider.Value = 50;
            }
        }
        finally
        {
            _loadingCustomization = false;
        }

        // Applied in code as well as XAML: ContentDialog buttons need our Apple capsules, not
        // the system accent style (which can be any user accent colour, e.g. orange).
        if (Application.Current.Resources.TryGetValue("YoinksCompactPrimaryButtonStyle", out var primaryStyle)
            && primaryStyle is Style primaryButtonStyle)
        {
            PrimaryButtonStyle = primaryButtonStyle;
        }

        if (Application.Current.Resources.TryGetValue("YoinksCompactSecondaryButtonStyle", out var closeStyle)
            && closeStyle is Style closeButtonStyle)
        {
            CloseButtonStyle = closeButtonStyle;
        }
    }

    /// <summary>Prepares the dialog against the window's XamlRoot and loads current values.</summary>
    public async Task ShowSettingsAsync(Microsoft.UI.Xaml.XamlRoot root)
    {
        XamlRoot = root;

        // ContentDialog is a popup and otherwise follows the system theme, not the page's
        // effective theme (Auto can differ from the system, and the sun/moon toggle sets Light or
        // Dark explicitly). Match the page so the dialog never opens in the opposite palette.
        if (_app.MainWindowRoot is { } page)
        {
            RequestedTheme = page.ActualTheme;
        }

        LoadDraft(_settings.Current);

        // Live preview: the dialog edits the draft and reflects it immediately on the page and
        // backdrop. Closing with Cancel restores the baseline (see ShowSettingsAsync below).
        _liveBaseline = _settings.Current;
        _saved = false;
        _settings.Preview(_liveBaseline);
        _customTabActive = false;
        ShowTab(general: true);

        // 1. Paint tool rows from the snapshot the main view model already has (no process
        //    launches, no waiting).
        LoadCachedToolStatus();

        // 2. Show the dialog right away. Tool probes start only after the dialog has opened,
        //    so no file-system work or process launch sits on the open path.
        PrimaryButtonClick += OnPrimaryButtonClick;
        CloseButtonClick += OnCloseButtonClick;
        Opened += OnOpened;

        _log.Info("Settings: draft loaded; calling ShowAsync.");

        try
        {
            await ShowAsync();
            _log.Info("Settings: ShowAsync returned (dialog hidden).");

            // Apply only after the dialog is fully hidden: switching the page theme while the
            // ContentDialog is still in the tree made Save feel ~2.8s slow. Theme, hotkey and tool
            // re-discovery now run on the main page only, and only for values that actually changed.
            ApplySavedSettings();
        }
        finally
        {
            PrimaryButtonClick -= OnPrimaryButtonClick;
            CloseButtonClick -= OnCloseButtonClick;
            Opened -= OnOpened;
            _probeCts?.Cancel();

            // Cancel / Esc / X (closed without saving): the draft was applied live for preview;
            // put the previously saved appearance back (the settings file was never touched).
            // After a successful Save `_saved` is true: keep the saved draft, do NOT revert.
            if (!_saved && _liveBaseline is not null)
            {
                _settings.Preview(_liveBaseline);
                _app.RefreshAppearanceAfterPreview();
                _log.Info("Settings: closed without saving; live preview restored to the previous appearance.");
            }
            else if (_saved)
            {
                _log.Info("Settings: saved; the new appearance stays applied.");
            }
        }
    }

    private void OnCloseButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // Close button («Отмена») = cancel. Nothing was written; ShowSettingsAsync's finally
        // restores the live preview to _liveBaseline (the saved appearance).
        _log.Info("Settings: cancel clicked.");
    }

    private void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        _log.Info("Settings: Opened event fired; starting background probe.");

        // 3. Re-probe in the background; rows fill in progressively while the dialog is open.
        _ = RefreshToolStatusAsync();
    }

    /// <summary>Validates and saves when the user presses the primary button; keeps the dialog
    /// open with an inline error if validation fails.</summary>
    private async void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var clickClock = System.Diagnostics.Stopwatch.StartNew();
        _log.Info("Settings: save clicked.");
        var deferral = args.GetDeferral();
        try
        {
            args.Cancel = !await SaveDraftAsync();
            _log.Info($"Settings: save handler finished in {clickClock.ElapsedMilliseconds} ms (cancel={args.Cancel}).");
        }
        finally
        {
            deferral.Complete();
        }
    }

    private void LoadDraft(AppSettings settings)
    {
        _draft = settings;

        FolderText.Text = settings.DownloadDirectory ?? ShellService.ResolveDefaultDownloadDirectory();

        switch (settings.Theme)
        {
            case AppTheme.Light:
                ThemeLight.IsChecked = true;
                break;
            case AppTheme.Dark:
                ThemeDark.IsChecked = true;
                break;
            default:
                ThemeAuto.IsChecked = true;
                break;
        }

        HotkeyBox.Text = settings.Hotkey;
        MinimizeToTrayCheck.IsChecked = settings.MinimizeToTrayOnClose;
        ErrorText.Visibility = Visibility.Collapsed;
        CustomErrorText.Visibility = Visibility.Collapsed;
        LoadCustomization(settings);
    }

    // ---- Customisation tab ---------------------------------------------------------

    private void LoadCustomization(AppSettings settings)
    {
        _loadingCustomization = true;
        try
        {
            _customSavedHex = settings.AccentColor;
            _customSavedDynamic = AppearanceRules.ParseAccentMode(settings.AccentMode) == AccentMode.Dynamic;

            var style = AppearanceRules.NormalizeStyle(settings.BackdropStyle);
            BackdropAmbientRadio.IsChecked = style == AppearanceRules.StyleAmbient;
            BackdropGlassRadio.IsChecked = style == AppearanceRules.StyleGlass;
            BackdropSolidRadio.IsChecked = style == AppearanceRules.StyleSolid;
            BackdropAnimatedCheck.IsChecked = settings.BackdropAnimated;
            BackdropSpeedSlider.Value = AppearanceRules.ClampSpeed(settings.BackdropSpeed) * 100;
            BackdropSpeedLabel.Text = $"{AppearanceRules.ClampSpeed(settings.BackdropSpeed):0.0#}×";
            CrossfadeCheck.IsChecked = settings.ThemeCrossfade ?? true;
            CompletionToastCheck.IsChecked = settings.CompletionToast;
            AccentHexBox.Text = settings.AccentColor ?? string.Empty;
            AccentDynamicToggle.IsOn = _customSavedDynamic;

            // Glass fine-tuning.
            GlassBrightnessSlider.Value = GlassStyleRules.ClampPercent(settings.GlassBrightness, GlassStyleRules.DefaultBrightness);
            GlassTransparencySlider.Value = GlassStyleRules.ClampPercent(settings.GlassTransparency, GlassStyleRules.DefaultTransparency);
            GlassContrastSlider.Value = GlassStyleRules.ClampPercent(settings.GlassContrast, GlassStyleRules.DefaultContrast);
            GlassBrightnessLabel.Text = $"{GlassBrightnessSlider.Value:0}%";
            GlassTransparencyLabel.Text = $"{GlassTransparencySlider.Value:0}%";
            GlassContrastLabel.Text = $"{GlassContrastSlider.Value:0}%";
            var density = GlassStyleRules.ParseDensity(settings.GlassDensity);
            GlassDensityThinRadio.IsChecked = density == GlassDensity.Thin;
            GlassDensityBaseRadio.IsChecked = density == GlassDensity.Base;
            GlassDensityDenseRadio.IsChecked = density == GlassDensity.Dense;
            var tint = GlassStyleRules.ParseTint(settings.GlassTint);
            GlassTintNeutralRadio.IsChecked = tint == GlassTintMode.Neutral;
            GlassTintAccentRadio.IsChecked = tint == GlassTintMode.Accent;
            GlassTintWarmRadio.IsChecked = tint == GlassTintMode.Warm;
            GlassTintCoolRadio.IsChecked = tint == GlassTintMode.Cool;

            BuildSwatches(settings);
            UpdateCustomizationVisibility();
            UpdateAccentPreviewNote();
        }
        finally
        {
            _loadingCustomization = false;
        }
    }

    private void BuildSwatches(AppSettings settings)
    {
        AccentSwatches.Children.Clear();
        var dark = ActualTheme == ElementTheme.Dark;
        var selectedBase = AccentScheme.ResolveBase(
            AppearanceRules.ParseAccentMode(settings.AccentMode), settings.AccentColor, settings.BackdropPalette, dark);

        // If the user picked a custom hex not in the preset list, show it as an extra swatch so
        // the current accent is always visible in the row.
        var presets = AccentScheme.Presets.ToList();
        if (ColorMath.TryParseHex(settings.AccentColor, out var customColor)
            && AppearanceRules.ParseAccentMode(settings.AccentMode) != AccentMode.Dynamic
            && presets.All(p => ColorMath.ParseHex(p.Hex) != customColor))
        {
            presets.Insert(0, new AccentScheme.Preset("Свой", customColor.Hex));
        }

        foreach (var preset in presets)
        {
            var color = ColorMath.ParseHex(preset.Hex);
            var chip = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, color.R, color.G, color.B)),
                BorderThickness = new Thickness(color == selectedBase ? 2 : 1),
                BorderBrush = new SolidColorBrush(color == selectedBase
                    ? (dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black)
                    : (dark ? Windows.UI.Color.FromArgb(80, 255, 255, 255) : Windows.UI.Color.FromArgb(60, 0, 0, 0))),
            };
            ToolTipService.SetToolTip(chip, $"{preset.Name} {preset.Hex}");
            AutomationProperties.SetName(chip, $"{preset.Name} {preset.Hex}");

            var button = new Button
            {
                Style = (Style)Application.Current.Resources["YoinksSwatchButtonStyle"],
                Content = chip,
                Tag = preset.Hex,
                Margin = new Thickness(0),
                Padding = new Thickness(3),
            };
            AutomationProperties.SetName(button, $"{preset.Name} {preset.Hex}");
            AutomationProperties.SetAutomationId(button, $"AccentSwatch_{preset.Hex.TrimStart('#')}");
            button.Click += OnAccentSwatchClick;
            AccentSwatches.Children.Add(button);
        }

        PaletteSwatches.Children.Clear();
        foreach (var palette in BackdropPalettes.All)
        {
            var stops = BackdropPalettes.DarkStops(palette.Id);
            var gradient = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0.5), EndPoint = new Windows.Foundation.Point(1, 0.5) };
            for (var i = 0; i < stops.Length; i++)
            {
                gradient.GradientStops.Add(new GradientStop
                {
                    Offset = i / (double)(stops.Length - 1),
                    Color = Windows.UI.Color.FromArgb(255, stops[i].R, stops[i].G, stops[i].B),
                });
            }

            var isSelected = palette.Id == BackdropPalettes.Normalize(settings.BackdropPalette);
            var chip = new Border
            {
                Width = 46,
                Height = 26,
                CornerRadius = new CornerRadius(8),
                Background = gradient,
                BorderThickness = new Thickness(isSelected ? 2 : 1),
                BorderBrush = new SolidColorBrush(isSelected
                    ? (dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black)
                    : (dark ? Windows.UI.Color.FromArgb(70, 255, 255, 255) : Windows.UI.Color.FromArgb(50, 0, 0, 0))),
            };
            var button = new Button
            {
                Style = (Style)Application.Current.Resources["YoinksSwatchButtonStyle"],
                Content = chip,
                Tag = palette.Id,
                Padding = new Thickness(3),
            };
            var name = $"{palette.Title} — {palette.Description}";
            ToolTipService.SetToolTip(button, name);
            AutomationProperties.SetName(button, $"Палитра {palette.Title}");
            AutomationProperties.SetAutomationId(button, $"PaletteSwatch_{palette.Id}");
            button.Click += OnPaletteSwatchClick;
            PaletteSwatches.Children.Add(button);
        }
    }

    private void OnAccentSwatchClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string hex })
        {
            AccentDynamicToggle.IsOn = false;
            AccentHexBox.Text = hex;
            ApplyDraft(accentColor: hex, accentMode: "fixed");
        }
    }

    private void OnPaletteSwatchClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id })
        {
            ApplyDraft(backdropPalette: id);
        }
    }

    private void OnAccentHexChanged(object sender, TextChangedEventArgs e)
    {
        if (_loadingCustomization)
        {
            return;
        }

        if (ColorMath.TryParseHex(AccentHexBox.Text, out var c))
        {
            CustomErrorText.Visibility = Visibility.Collapsed;
            AccentApplyButton.IsEnabled = true;
        }
        else
        {
            AccentApplyButton.IsEnabled = false;
        }
    }

    private void OnAccentApplyClick(object sender, RoutedEventArgs e)
    {
        if (!ColorMath.TryParseHex(AccentHexBox.Text, out var c))
        {
            ShowCustomError("Цвет должен быть в формате #RRGGBB, например #7C4DFF.");
            return;
        }

        AccentDynamicToggle.IsOn = false;
        ApplyDraft(accentColor: c.Hex, accentMode: "fixed");
    }

    private void OnAccentDynamicToggled(object sender, RoutedEventArgs e)
    {
        if (_loadingCustomization)
        {
            return;
        }

        ApplyDraft(accentMode: AccentDynamicToggle.IsOn ? "dynamic" : "fixed");
    }

    private void OnBackdropStyleChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingCustomization)
        {
            return;
        }

        var style = ReferenceEquals(sender, BackdropGlassRadio)
            ? AppearanceRules.StyleGlass
            : ReferenceEquals(sender, BackdropSolidRadio)
                ? AppearanceRules.StyleSolid
                : AppearanceRules.StyleAmbient;
        ApplyDraft(backdropStyle: style);
    }

    private void OnBackdropAnimatedChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingCustomization)
        {
            return;
        }

        ApplyDraft(backdropAnimated: BackdropAnimatedCheck.IsChecked == true);
    }

    private void OnBackdropSpeedChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loadingCustomization)
        {
            return;
        }

        var speed = AppearanceRules.ClampSpeed(BackdropSpeedSlider.Value / 100.0);
        BackdropSpeedLabel.Text = $"{speed:0.0#}×";

        // Moving the speed slider while the animation is off clearly means "I want it moving":
        // switch «Анимация фона» on so the slider always has a visible effect.
        if (!_draft.BackdropAnimated)
        {
            _loadingCustomization = true;
            try
            {
                BackdropAnimatedCheck.IsChecked = true;
            }
            finally
            {
                _loadingCustomization = false;
            }

            ApplyDraft(backdropSpeed: speed, backdropAnimated: true);
            return;
        }

        ApplyDraft(backdropSpeed: speed);
    }

    // ---- Glass fine-tuning handlers ----

    private void OnGlassBrightnessChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loadingCustomization) return;
        GlassBrightnessLabel.Text = $"{GlassBrightnessSlider.Value:0}%";
        ApplyDraft(glassBrightness: GlassBrightnessSlider.Value);
    }

    private void OnGlassTransparencyChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loadingCustomization) return;
        GlassTransparencyLabel.Text = $"{GlassTransparencySlider.Value:0}%";
        ApplyDraft(glassTransparency: GlassTransparencySlider.Value);
    }

    private void OnGlassContrastChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loadingCustomization) return;
        GlassContrastLabel.Text = $"{GlassContrastSlider.Value:0}%";
        ApplyDraft(glassContrast: GlassContrastSlider.Value);
    }

    private void OnGlassDensityChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingCustomization) return;
        var density = ReferenceEquals(sender, GlassDensityThinRadio)
            ? GlassDensity.Thin
            : ReferenceEquals(sender, GlassDensityDenseRadio)
                ? GlassDensity.Dense
                : GlassDensity.Base;
        ApplyDraft(glassDensity: GlassStyleRules.DensityId(density));
    }

    private void OnGlassTintChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingCustomization) return;
        var tint = ReferenceEquals(sender, GlassTintAccentRadio) ? GlassTintMode.Accent
            : ReferenceEquals(sender, GlassTintWarmRadio) ? GlassTintMode.Warm
            : ReferenceEquals(sender, GlassTintCoolRadio) ? GlassTintMode.Cool
            : GlassTintMode.Neutral;
        ApplyDraft(glassTint: GlassStyleRules.TintId(tint));
    }

    private void OnGlassResetClick(object sender, RoutedEventArgs e)
    {
        _loadingCustomization = true;
        try
        {
            GlassBrightnessSlider.Value = GlassStyleRules.DefaultBrightness;
            GlassTransparencySlider.Value = GlassStyleRules.DefaultTransparency;
            GlassContrastSlider.Value = GlassStyleRules.DefaultContrast;
            GlassBrightnessLabel.Text = $"{GlassStyleRules.DefaultBrightness:0}%";
            GlassTransparencyLabel.Text = $"{GlassStyleRules.DefaultTransparency:0}%";
            GlassContrastLabel.Text = $"{GlassStyleRules.DefaultContrast:0}%";
            GlassDensityBaseRadio.IsChecked = true;
            GlassTintNeutralRadio.IsChecked = true;
        }
        finally
        {
            _loadingCustomization = false;
        }

        ApplyDraft(
            glassBrightness: GlassStyleRules.DefaultBrightness,
            glassTransparency: GlassStyleRules.DefaultTransparency,
            glassContrast: GlassStyleRules.DefaultContrast,
            glassDensity: "base",
            glassTint: "neutral");
    }

    private void ApplyDraft(
        string? accentColor = null,
        string? accentMode = null,
        string? backdropPalette = null,
        string? backdropStyle = null,
        bool? backdropAnimated = null,
        double? backdropSpeed = null,
        double? glassBrightness = null,
        double? glassTransparency = null,
        double? glassContrast = null,
        string? glassDensity = null,
        string? glassTint = null)
    {
        _draft = _draft with
        {
            AccentColor = accentColor ?? _draft.AccentColor,
            AccentMode = accentMode ?? _draft.AccentMode,
            BackdropPalette = backdropPalette ?? _draft.BackdropPalette,
            BackdropStyle = backdropStyle ?? _draft.BackdropStyle,
            BackdropAnimated = backdropAnimated ?? _draft.BackdropAnimated,
            BackdropSpeed = backdropSpeed ?? _draft.BackdropSpeed,
            GlassBrightness = glassBrightness ?? _draft.GlassBrightness,
            GlassTransparency = glassTransparency ?? _draft.GlassTransparency,
            GlassContrast = glassContrast ?? _draft.GlassContrast,
            GlassDensity = glassDensity ?? _draft.GlassDensity,
            GlassTint = glassTint ?? _draft.GlassTint,
        };

        _settings.Preview(_draft);
        _app.RefreshAppearanceAfterPreview();
        BuildSwatches(_draft);
        UpdateCustomizationVisibility();
        UpdateAccentPreviewNote();
    }

    private void UpdateCustomizationVisibility()
    {
        var style = AppearanceRules.NormalizeStyle(_draft.BackdropStyle);
        var glass = style == AppearanceRules.StyleGlass;
        var ambient = style == AppearanceRules.StyleAmbient;

        PalettePanel.Visibility = ambient ? Visibility.Visible : Visibility.Collapsed;
        AnimationPanel.Visibility = ambient ? Visibility.Visible : Visibility.Collapsed;
        GlassPanel.Visibility = glass ? Visibility.Visible : Visibility.Collapsed;

        // Speed only matters while the shimmer is running: keep the slider usable (moving it
        // switches the animation on, see OnBackdropSpeedChanged) but dim the value and explain in
        // the hint when the animation is off.
        var animated = _draft.BackdropAnimated;
        BackdropSpeedLabel.Opacity = animated ? 1 : 0.45;

        // In glass mode the page uses a glass-tuned scrim and text palette (set by
        // PersonalizationService.ApplySurfaces); the hint explains the OS requirement.
        BackdropStyleHint.Text = glass
            ? "Окно и карточки полупрозрачны: системный акрилик размывает фон. Для живого размытия нужны включённые «Эффекты прозрачности» в Windows (Параметры → Персонализация → Цвета). Ниже — яркость, прозрачность, контраст, плотность и оттенок стекла."
            : style == AppearanceRules.StyleSolid
                ? "Сплошной цвет темы без градиента и без анимации."
                : "Живой градиент за содержимым: палитра, скорость и включение анимации настраиваются ниже." +
                  (_draft.BackdropAnimated ? string.Empty : " Сейчас анимация фона выключена — движение слайдера скорости включит её.");
    }

    private void UpdateAccentPreviewNote()
    {
        var dark = ActualTheme == ElementTheme.Dark;
        var dynamic = AppearanceRules.ParseAccentMode(_draft.AccentMode) == AccentMode.Dynamic;
        var scheme = AppearanceRules.ResolveAccent(_draft.AccentMode, _draft.AccentColor, _draft.BackdropPalette, dark);
        var hex = scheme.Accent.Hex;
        AccentPreviewNote.Text = dynamic
            ? $"Динамический: {hex} — взят из палитры фона и подстроен под контраст."
            : $"Сейчас: {hex}.";

        // Keep the dialog's own radios, checkboxes and sliders on the chosen accent (their XAML
        // defaults are Apple blue, so a custom/dynamic accent would otherwise not reach them).
        try
        {
            _app.Personalization.ApplyDialogAccent(Resources, scheme);
        }
        catch (Exception ex)
        {
            _log.Warn("Applying the accent to the settings dialog failed: " + ex.Message);
        }
    }

    private void ShowCustomError(string message)
    {
        CustomErrorText.Text = message;
        CustomErrorText.Visibility = Visibility.Visible;
    }

    private void ShowTab(bool general)
    {
        _customTabActive = !general;
        GeneralScroll.Visibility = general ? Visibility.Visible : Visibility.Collapsed;
        CustomScroll.Visibility = general ? Visibility.Collapsed : Visibility.Visible;

        // Selected tab gets the accent fill, the other a bordered neutral capsule. Both buttons
        // keep the same height (34) so the strip does not jump when switching.
        var primaryStyle = (Style)Application.Current.Resources["YoinksCompactPrimaryButtonStyle"];
        var secondaryStyle = (Style)Application.Current.Resources["YoinksCompactSecondaryButtonStyle"];

        TabGeneral.Style = general ? primaryStyle : secondaryStyle;
        TabCustom.Style = general ? secondaryStyle : primaryStyle;
        TabHint.Text = "";
    }

    private void OnTabGeneralClick(object sender, RoutedEventArgs e) => ShowTab(general: true);

    private void OnTabCustomClick(object sender, RoutedEventArgs e) => ShowTab(general: false);

    /// <summary>Renders tool rows from the main view model's cached discovery result, so the
    /// first frame of the dialog is complete without waiting for any process.</summary>
    private void LoadCachedToolStatus()
    {
        var snapshot = _app.ActiveViewModel?.ToolSnapshot;

        SetStatusFromSnapshot(YtDlpStatus, snapshot, ToolKind.YtDlp);
        SetStatusFromSnapshot(FfmpegStatus, snapshot, ToolKind.Ffmpeg);
        SetStatusFromSnapshot(FfprobeStatus, snapshot, ToolKind.Ffprobe);
        SetStatusFromSnapshot(DenoStatus, snapshot, ToolKind.Deno);
    }

    private static void SetStatusFromSnapshot(
        TextBlock block,
        IReadOnlyDictionary<ToolKind, ToolInfo>? snapshot,
        ToolKind kind)
    {
        block.Text = snapshot is not null && snapshot.TryGetValue(kind, out var info)
            ? Describe(info)
            : "Проверка…";
    }

    /// <summary>
    /// Re-probes the four tools against the current draft paths. Each row updates independently
    /// as soon as its probe finishes; a newer call cancels an older probe run.
    /// </summary>
    private async Task RefreshToolStatusAsync()
    {
        _probeCts?.Cancel();
        var cts = new CancellationTokenSource();
        _probeCts = cts;

        var draft = _draft;
        var locator = new ToolLocator(
            savedPath: kind => kind switch
            {
                ToolKind.YtDlp => draft.YtDlpPath,
                ToolKind.Ffmpeg => draft.FfmpegPath,
                ToolKind.Ffprobe => draft.FfprobePath,
                ToolKind.Deno => draft.DenoPath,
                _ => null,
            },
            pathEnvironment: null);

        var rows = new (ToolKind Kind, TextBlock Block)[]
        {
            (ToolKind.YtDlp, YtDlpStatus),
            (ToolKind.Ffmpeg, FfmpegStatus),
            (ToolKind.Ffprobe, FfprobeStatus),
            (ToolKind.Deno, DenoStatus),
        };

        await Task.WhenAll(rows.Select(async row =>
        {
            try
            {
                // Process probing is blocking work (four launches, ~1.4s before the first await
                // returns) — keep it off the UI thread so the dialog never freezes while it opens.
                var info = await Task.Run(() => locator.LocateAsync(row.Kind, cts.Token), cts.Token);
                if (!cts.Token.IsCancellationRequested)
                {
                    row.Block.Text = Describe(info);
                }
            }
            catch (OperationCanceledException)
            {
                // Superseded by a newer probe or the dialog closed.
            }
            catch (Exception ex)
            {
                _log.Error($"Tool probe failed for {row.Kind}.", ex);
                if (!cts.Token.IsCancellationRequested)
                {
                    row.Block.Text = "ошибка проверки";
                }
            }
        }));
    }

    private static string Describe(ToolInfo info)
    {
        if (!info.Found)
        {
            return "не найден";
        }

        // Show the short version string, not the full path, to keep rows readable.
        var version = info.Version ?? "найден";
        return version.Length > 54 ? version[..54] + "…" : version;
    }

    private async Task<bool> SaveDraftAsync()
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var theme = ThemeDark.IsChecked == true
            ? AppTheme.Dark
            : ThemeLight.IsChecked == true
                ? AppTheme.Light
                : AppTheme.Auto;

        var hotkey = HotkeyBox.Text.Trim();
        if (hotkey.Length > 0 && !HotkeyGestureLooksValid(hotkey))
        {
            ShowError("Некорректная комбинация клавиш. Пример: Ctrl+Shift+Y");
            return false;
        }

        var updated = _draft with
        {
            Theme = theme,
            Hotkey = hotkey.Length == 0 ? "Ctrl+Shift+Y" : hotkey,
            MinimizeToTrayOnClose = MinimizeToTrayCheck.IsChecked == true,
            ThemeCrossfade = CrossfadeCheck.IsChecked == true,
            CompletionToast = CompletionToastCheck.IsChecked == true,
        };

        // Baseline = what was on disk when the dialog opened. NOT _settings.Current: the live
        // preview has already overwritten Current with the draft, so comparing against it would
        // hide every change (accent/palette/style) from the post-close apply step.
        var before = _liveBaseline ?? _settings.Current;

        if (!_settings.Save(updated))
        {
            ShowError("Не удалось сохранить настройки.");
            return false;
        }

        _draft = updated;
        _beforeSave = before;
        _savedDraft = updated;
        _saved = true;
        _log.Info("Settings: saved to disk; applying after the dialog closes.");
        return await Task.FromResult(true);
    }

    /// <summary>
    /// Applies the saved values on the main page after the dialog has closed. Only changed values
    /// are touched, and tool re-discovery runs off the UI thread, so Save no longer blocks the
    /// gear button or the theme switch.
    /// </summary>
    private void ApplySavedSettings()
    {
        if (_beforeSave is null || _savedDraft is null)
        {
            return;
        }

        var before = _beforeSave;
        var after = _savedDraft;
        _beforeSave = null;
        _savedDraft = null;

        if (before.Theme != after.Theme)
        {
            _ = _app.ReapplyThemeAnimatedAsync();
        }

        if (!string.Equals(before.Hotkey, after.Hotkey, StringComparison.OrdinalIgnoreCase))
        {
            _app.ReapplyHotkey();
        }

        var vm = _app.ActiveViewModel;
        if (before.DownloadDirectory != after.DownloadDirectory
            || before.MinimizeToTrayOnClose != after.MinimizeToTrayOnClose)
        {
            vm?.ReloadSettings();
        }

        if (before.YtDlpPath != after.YtDlpPath
            || before.FfmpegPath != after.FfmpegPath
            || before.FfprobePath != after.FfprobePath
            || before.DenoPath != after.DenoPath)
        {
            // RefreshToolsAsync offloads its probes to the thread pool.
            _ = vm?.RefreshToolsAsync();
        }

        // Appearance: the dialog already applied the draft live; re-sync once more after close so
        // the final saved state is reflected (and any glass/solid switch is settled).
        if (before.AccentMode != after.AccentMode
            || before.AccentColor != after.AccentColor
            || before.BackdropPalette != after.BackdropPalette
            || before.BackdropStyle != after.BackdropStyle
            || before.BackdropAnimated != after.BackdropAnimated
            || before.BackdropSpeed != after.BackdropSpeed
            || before.ThemeCrossfade != after.ThemeCrossfade
            || before.GlassBrightness != after.GlassBrightness
            || before.GlassTransparency != after.GlassTransparency
            || before.GlassContrast != after.GlassContrast
            || before.GlassDensity != after.GlassDensity
            || before.GlassTint != after.GlassTint
            || before.CompletionToast != after.CompletionToast)
        {
            _app.RefreshAppearanceAfterPreview();
        }

        _log.Info($"Settings: appearance applied (theme={after.Theme}, accent={after.AccentMode}/{after.AccentColor ?? "default"}, backdrop={after.BackdropStyle}/{after.BackdropPalette}, speed={after.BackdropSpeed:0.0}, animated={after.BackdropAnimated}, glass={after.GlassBrightness:0}/{after.GlassTransparency:0}/{after.GlassContrast:0} {after.GlassDensity}/{after.GlassTint}).");
    }

    private static bool HotkeyGestureLooksValid(string gesture) =>
        Services.HotkeyService.TryParseGesturePublic(gesture, out _);

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private async void OnPickFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var shell = new ShellService(_hwndProvider);
            var picked = await shell.PickFolderAsync(_draft.DownloadDirectory);
            if (string.IsNullOrEmpty(picked))
            {
                return;
            }

            _draft = _draft with { DownloadDirectory = picked };
            FolderText.Text = picked;
        }
        catch (Exception ex)
        {
            _log.Error("Folder picker failed.", ex);
            ShowError("Не удалось выбрать папку.");
        }
    }

    private async void OnPickToolClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tool })
        {
            return;
        }

        try
        {
            var shell = new ShellService(_hwndProvider);
            var path = await shell.PickFileAsync("Выберите исполняемый файл", "Исполняемые файлы", [".exe"]);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            _draft = tool switch
            {
                "ytdlp" => _draft with { YtDlpPath = path },
                "ffmpeg" => _draft with { FfmpegPath = path },
                "ffprobe" => _draft with { FfprobePath = path },
                "deno" => _draft with { DenoPath = path },
                _ => _draft,
            };

            // Reflect the pick immediately; probe in the background (the dialog stays usable).
            var row = tool switch
            {
                "ytdlp" => YtDlpStatus,
                "ffmpeg" => FfmpegStatus,
                "ffprobe" => FfprobeStatus,
                "deno" => DenoStatus,
                _ => null,
            };
            if (row is not null)
            {
                row.Text = "Проверка…";
            }

            _ = RefreshToolStatusAsync();
        }
        catch (Exception ex)
        {
            _log.Error("Tool picker failed.", ex);
            ShowError("Не удалось выбрать файл.");
        }
    }
}

