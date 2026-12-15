namespace Yoinks.Interop;

using System.Runtime.InteropServices;

/// <summary>
/// Resolves Windows "known folders". The Downloads folder must be resolved through
/// SHGetKnownFolderPath because the user can redirect it; <c>Environment.SpecialFolder</c>
/// has no Downloads member and <c>Windows.Storage.KnownFolders</c> requires package identity.
/// </summary>
public static class KnownFolders
{
    /// <summary>
    /// Returns the user's Downloads folder (honouring redirection), or null when it cannot
    /// be resolved. Never returns a path containing an unexpanded environment variable.
    /// </summary>
    public static string? GetDownloadsPath()
    {
        var ptr = IntPtr.Zero;
        try
        {
            var hr = NativeMethods.SHGetKnownFolderPath(
                in NativeMethods.FolderIdDownloads,
                0,
                IntPtr.Zero,
                out ptr);

            if (hr != 0 || ptr == IntPtr.Zero)
            {
                return null;
            }

            var path = Marshal.PtrToStringUni(ptr);
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            return Directory.Exists(path) ? path : NullIfMissing(path);
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (ptr != IntPtr.Zero)
            {
                NativeMethods.CoTaskMemFree(ptr);
            }
        }
    }

    private static string? NullIfMissing(string path) => Directory.Exists(path) ? path : null;
}
