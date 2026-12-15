namespace Yoinks.Tests;

using Xunit;
using Yoinks.Core.Files;

/// <summary>
/// File naming decides what the user ends up with on disk, so the rules are strict:
/// no invalid characters, no reserved device names, never overwrite, and stay inside the
/// target directory.
/// </summary>
public sealed class FileNamingTests
{
    [Theory]
    [InlineData("Me at the zoo", "Me at the zoo")]
    [InlineData("  spaced  out  ", "spaced out")]
    [InlineData("a/b\\c:d*e?f\"g<h>i|j", "a b c d e f g h i j")]
    [InlineData("tabs\tand\nnewlines", "tabs and newlines")]
    [InlineData("trailing dots...", "trailing dots")]
    [InlineData("trailing spaces   ", "trailing spaces")]
    public void Sanitizes_titles(string input, string expected)
    {
        Assert.Equal(expected, FileNaming.SanitizeStem(input));
    }

    [Fact]
    public void Empty_or_whitespace_title_gets_a_fallback()
    {
        Assert.Equal("video", FileNaming.SanitizeStem(null));
        Assert.Equal("video", FileNaming.SanitizeStem(""));
        Assert.Equal("video", FileNaming.SanitizeStem("   "));
        Assert.Equal("video", FileNaming.SanitizeStem("///"));
    }

    [Theory]
    [InlineData("CON")]
    [InlineData("PRN")]
    [InlineData("AUX")]
    [InlineData("NUL")]
    [InlineData("COM1")]
    [InlineData("LPT9")]
    public void Escapes_reserved_device_names(string reserved)
    {
        var sanitized = FileNaming.SanitizeStem(reserved);
        Assert.NotEqual(reserved, sanitized);
        Assert.StartsWith("_", sanitized);
    }

    [Fact]
    public void Builds_name_with_id_to_avoid_same_title_collisions()
    {
        var name = FileNaming.BuildFileName("Same Title", "abc123", "mp4");
        Assert.Equal("Same Title [abc123].mp4", name);
    }

    [Fact]
    public void Omits_unknown_id()
    {
        Assert.Equal("Title.mp4", FileNaming.BuildFileName("Title", "unknown", "mp4"));
        Assert.Equal("Title.mp4", FileNaming.BuildFileName("Title", null, "mp4"));
        Assert.Equal("Title.mp4", FileNaming.BuildFileName("Title", "", "mp4"));
    }

    [Fact]
    public void Normalizes_extension_without_dot()
    {
        // Extensions are normalised to lower case without a leading dot.
        Assert.Equal("Title [abc].mp4", FileNaming.BuildFileName("Title", "abc", ".mp4"));
        Assert.Equal("Title [abc].mp4", FileNaming.BuildFileName("Title", "abc", "MP4"));
    }

    [Fact]
    public void Truncates_long_titles_but_keeps_extension()
    {
        var longTitle = new string('a', 400);
        var name = FileNaming.BuildFileName(longTitle, "abcdefgh", "mp4");

        Assert.True(name.Length <= FileNaming.MaxFileNameLength + 5, $"length {name.Length}");
        Assert.EndsWith(".mp4", name);
        Assert.Contains("[abcdefgh]", name);
    }

    [Fact]
    public void NormalizeExtension_defaults_to_bin()
    {
        Assert.Equal("bin", FileNaming.NormalizeExtension(null));
        Assert.Equal("bin", FileNaming.NormalizeExtension(""));
        Assert.Equal("bin", FileNaming.NormalizeExtension("."));
        Assert.Equal("mp3", FileNaming.NormalizeExtension(".MP3"));
    }

    [Fact]
    public void ResolveCollision_returns_plain_name_when_free()
    {
        using var temp = new TempDirectory();
        var resolved = FileNaming.ResolveCollision(temp.Path, "video.mp4");
        Assert.Equal(Path.Combine(temp.Path, "video.mp4"), resolved);
    }

    [Fact]
    public void ResolveCollision_never_returns_an_existing_path()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "video.mp4"), "existing");

        var resolved = FileNaming.ResolveCollision(temp.Path, "video.mp4");

        Assert.NotEqual(Path.Combine(temp.Path, "video.mp4"), resolved);
        Assert.False(File.Exists(resolved));
        Assert.Equal("video (2).mp4", Path.GetFileName(resolved));
    }

    [Fact]
    public void ResolveCollision_increments_until_free()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "video.mp4"), "x");
        File.WriteAllText(Path.Combine(temp.Path, "video (2).mp4"), "x");
        File.WriteAllText(Path.Combine(temp.Path, "video (3).mp4"), "x");

        var resolved = FileNaming.ResolveCollision(temp.Path, "video.mp4");
        Assert.Equal("video (4).mp4", Path.GetFileName(resolved));
    }

    [Fact]
    public void ResolveCollision_preserves_extension_with_compound_name()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(Path.Combine(temp.Path, "My Video [id].mp4"), "x");

        var resolved = FileNaming.ResolveCollision(temp.Path, "My Video [id].mp4");
        Assert.Equal("My Video [id] (2).mp4", Path.GetFileName(resolved));
    }

    [Fact]
    public void ResolveCollision_treats_directories_as_taken()
    {
        using var temp = new TempDirectory();
        Directory.CreateDirectory(Path.Combine(temp.Path, "video.mp4"));

        var resolved = FileNaming.ResolveCollision(temp.Path, "video.mp4");
        Assert.Equal("video (2).mp4", Path.GetFileName(resolved));
    }

    [Fact]
    public void IsInside_accepts_descendants()
    {
        var root = Path.Combine(Path.GetTempPath(), "root");
        Assert.True(FileNaming.IsInside(root, Path.Combine(root, "a.mp4")));
        Assert.True(FileNaming.IsInside(root, Path.Combine(root, "sub", "a.mp4")));
        Assert.True(FileNaming.IsInside(root, root));
    }

    [Fact]
    public void IsInside_rejects_siblings_and_parents()
    {
        var root = Path.Combine(Path.GetTempPath(), "root");
        Assert.False(FileNaming.IsInside(root, Path.Combine(Path.GetTempPath(), "other", "a.mp4")));
        Assert.False(FileNaming.IsInside(root, Path.GetTempPath()));
        Assert.False(FileNaming.IsInside(root, @"C:\Windows\System32\a.dll"));
    }

    [Fact]
    public void IsInside_rejects_prefix_lookalike_paths()
    {
        var root = Path.Combine(Path.GetTempPath(), "root");
        var lookalike = Path.Combine(Path.GetTempPath(), "root-evil", "a.mp4");
        Assert.False(FileNaming.IsInside(root, lookalike));
    }

    [Fact]
    public void IsInside_handles_empty_input()
    {
        Assert.False(FileNaming.IsInside("", "a"));
        Assert.False(FileNaming.IsInside("root", ""));
    }

    /// <summary>Disposable temp directory used by filesystem tests.</summary>
    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "yoinks-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                {
                    Directory.Delete(Path, recursive: true);
                }
            }
            catch (IOException)
            {
            }
        }
    }
}
