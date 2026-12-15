using Yoinks.Core.Files;

namespace Yoinks.Core.Files;

/// <summary>
/// Filesystem operations for a single download job: a per-job temp folder, atomic move
/// of the finished artifact into the destination, and safe cleanup that never touches
/// anything outside the job's own temp directory.
/// </summary>
public interface IFileService
{
    /// <summary>Creates a unique per-job temp directory and returns its path.</summary>
    string CreateJobTempDirectory();

    /// <summary>
    /// Moves the finished file from the job temp folder to the destination, resolving
    /// name conflicts by appending " (2)", " (3)" etc. Returns the final path.
    /// </summary>
    string MoveToDestination(string sourcePath, string destinationDirectory, string desiredFileName);

    /// <summary>
    /// Deletes everything inside the job temp folder, then the folder itself. Restricts
    /// deletes to <paramref name="jobTempDirectory"/> so a stray path cannot wipe user data.
    /// </summary>
    void CleanupJob(string jobTempDirectory);

    /// <summary>Ensures the destination directory exists (creates it when needed).</summary>
    bool EnsureDirectory(string directory, out string? error);
}

public sealed class FileService : IFileService
{
    private readonly string _tempRoot;

    public FileService(string? tempRoot = null)
    {
        _tempRoot = tempRoot ?? Path.Combine(Path.GetTempPath(), "yoinks-temp");
    }

    public string CreateJobTempDirectory()
    {
        var job = Path.Combine(_tempRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(job);
        return job;
    }

    public string MoveToDestination(string sourcePath, string destinationDirectory, string desiredFileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(desiredFileName);

        Directory.CreateDirectory(destinationDirectory);

        var finalPath = FileNaming.ResolveCollision(destinationDirectory, desiredFileName);
        File.Move(sourcePath, finalPath);
        return finalPath;
    }

    public void CleanupJob(string jobTempDirectory)
    {
        if (string.IsNullOrWhiteSpace(jobTempDirectory) || !Directory.Exists(jobTempDirectory))
        {
            return;
        }

        var root = Path.GetFullPath(_tempRoot);
        var job = Path.GetFullPath(jobTempDirectory);

        // Safety: never delete anything that is not inside our own temp root.
        if (!FileNaming.IsInside(root, job))
        {
            return;
        }

        try
        {
            // Delete only files we own, then the now-empty directory tree.
            foreach (var file in Directory.EnumerateFiles(job, "*", SearchOption.AllDirectories))
            {
                TryDeleteFile(file);
            }

            Directory.Delete(job, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: a locked file (e.g. still being written) may survive; the OS
            // temp cleaner will reclaim it later. We never throw from cleanup.
        }
    }

    public bool EnsureDirectory(string directory, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(directory))
        {
            error = "Папка не указана.";
            return false;
        }

        try
        {
            Directory.CreateDirectory(directory);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static void TryDeleteFile(string file)
    {
        try
        {
            var attrs = File.GetAttributes(file);
            if ((attrs & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(file, attrs & ~FileAttributes.ReadOnly);
            }

            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
