namespace SecretScan.Scanning;

public static class FileEnumerator
{
    private static readonly EnumerationOptions ListingOptions = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
    };

    /// <summary>
    /// Lists the files under a root (or the root itself when it is a file). Directories named
    /// <c>.git</c> are skipped and reparse points (symlinks, junctions) are not followed.
    /// Inaccessible directories are reported through <paramref name="warn"/> and skipped.
    /// The order of the returned entries is unspecified; the scanner sorts them.
    /// </summary>
    public static IEnumerable<FileEntry> Enumerate(int rootIndex, ScanRoot root, Action<string> warn)
    {
        if (File.Exists(root.FullPath))
        {
            yield return new FileEntry(rootIndex, root, string.Empty, root.FullPath);
            yield break;
        }

        var pending = new Stack<string>();
        pending.Push(root.FullPath);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            List<FileSystemInfo> children;
            try
            {
                children = new DirectoryInfo(directory).EnumerateFileSystemInfos("*", ListingOptions).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                warn($"cannot list directory '{directory}': {ex.Message}");
                continue;
            }

            foreach (var child in children)
            {
                if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }

                if ((child.Attributes & FileAttributes.Directory) != 0)
                {
                    if (!string.Equals(child.Name, ".git", StringComparison.Ordinal))
                    {
                        pending.Push(child.FullName);
                    }

                    continue;
                }

                var relative = Path.GetRelativePath(root.FullPath, child.FullName).Replace('\\', '/');
                yield return new FileEntry(rootIndex, root, relative, child.FullName);
            }
        }
    }
}
