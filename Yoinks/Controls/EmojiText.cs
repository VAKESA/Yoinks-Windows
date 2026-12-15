namespace Yoinks.Controls;

using System.Globalization;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

/// <summary>
/// Attached property that fills a <see cref="TextBlock"/> with runs split by script coverage:
/// normal copy stays in the inherited (Inter) face, emoji clusters go to Segoe UI Emoji (so they
/// render in colour instead of WinUI's monochrome symbol fallback — e.g. the vertical "НОВЫЙ"
/// badge for U+1F195), symbols go to Segoe UI Symbol, and other scripts fall back to the system
/// UI face. Text is segmented into extended grapheme clusters, so ZWJ families, flags, skin
/// tones and keycaps stay together in one run.
///
/// Usage: <c>controls:EmojiText.Text="{x:Bind ViewModel.StatusTitle, Mode=OneWay}"</c> on a
/// TextBlock (do not set Text as well).
/// </summary>
public static class EmojiText
{
    private static readonly FontFamily EmojiFont = new("Segoe UI Emoji");
    private static readonly FontFamily SymbolFont = new("Segoe UI Symbol");
    private static readonly FontFamily SystemFallbackFont = new("Segoe UI Variable Text");

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.RegisterAttached(
            "Text",
            typeof(string),
            typeof(EmojiText),
            new PropertyMetadata(string.Empty, OnTextChanged));

    public static string GetText(DependencyObject element) => (string)element.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string value) => element.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBlock textBlock)
        {
            Apply(textBlock, e.NewValue as string ?? string.Empty);
        }
    }

    /// <summary>Rebuilds the inlines for <paramref name="text"/>.</summary>
    public static void Apply(TextBlock target, string? text)
    {
        target.Inlines.Clear();
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var enumerator = StringInfo.GetTextElementEnumerator(text);
        var buffer = new StringBuilder();
        FontFamily? runFont = null;

        while (enumerator.MoveNext())
        {
            var cluster = enumerator.GetTextElement();
            var font = Classify(cluster);

            if (!ReferenceEquals(font, runFont) && buffer.Length > 0)
            {
                AddRun(target, buffer.ToString(), runFont);
                buffer.Clear();
            }

            runFont = font;
            buffer.Append(cluster);
        }

        if (buffer.Length > 0)
        {
            AddRun(target, buffer.ToString(), runFont);
        }
    }

    private static void AddRun(TextBlock target, string text, FontFamily? font)
    {
        var run = new Run { Text = text };
        if (font is not null)
        {
            run.FontFamily = font;
        }

        target.Inlines.Add(run);
    }

    /// <summary>Chooses the fallback face for one extended grapheme cluster; null = inherit.</summary>
    private static FontFamily? Classify(string cluster)
    {
        var hasEmoji = false;
        var hasSymbol = false;
        var needsSystem = false;

        foreach (var rune in cluster.EnumerateRunes())
        {
            var cp = rune.Value;
            if (IsEmoji(cp))
            {
                hasEmoji = true;
            }
            else if (IsSymbol(cp))
            {
                hasSymbol = true;
            }
            else if (NeedsSystemFallback(cp))
            {
                needsSystem = true;
            }
        }

        if (hasEmoji)
        {
            return EmojiFont;
        }

        if (needsSystem)
        {
            return SystemFallbackFont;
        }

        return hasSymbol ? SymbolFont : null;
    }

    private static bool IsEmoji(int cp) =>
        (cp >= 0x1F000 && cp <= 0x1FAFF)                 // emoji & pictographs, flags, skin tones
        || (cp >= 0x2600 && cp <= 0x27BF)                // misc symbols + dingbats (✨ ❤️ etc.)
        || (cp >= 0x2B00 && cp <= 0x2BFF)                // stars, squares, arrows
        || cp is 0x231A or 0x231B or 0x23F0 or 0x23F3
        || (cp >= 0x23E9 && cp <= 0x23EC)
        || (cp >= 0x23F8 && cp <= 0x23FA)
        || cp is 0xFE0F or 0x20E3 or 0x200D;             // presentation selectors / ZWJ / keycap

    private static bool IsSymbol(int cp) =>
        (cp >= 0x2190 && cp <= 0x2BFF)                   // arrows, math, technical, geometric
        || (cp >= 0x2900 && cp <= 0x297F)
        || (cp >= 0x3000 && cp <= 0x303F);               // CJK symbols & punctuation

    private static bool NeedsSystemFallback(int cp) =>
        cp >= 0x2E80                                    // CJK, kana, hangul, fullwidth forms
        || (cp >= 0x0590 && cp <= 0x08FF)               // Hebrew, Arabic, Syriac, Thaana, NKo
        || (cp >= 0x0900 && cp <= 0x0DFF)               // Indic scripts
        || (cp >= 0x0E00 && cp <= 0x0E7F)               // Thai, Lao
        || (cp >= 0x10A0 && cp <= 0x10FF)               // Georgian
        || (cp >= 0x1100 && cp <= 0x11FF);              // Hangul Jamo
}
