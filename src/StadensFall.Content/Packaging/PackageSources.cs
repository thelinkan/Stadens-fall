namespace StadensFall.Content.Packaging;

/// <summary>
/// A package in a directory (the development layout, contracts section 1). Symbolic links and reparse points are listed with
/// <see cref="PackageFileEntry.IsLink"/> and are never followed or read. Enumeration order does not matter: the list is sorted by ordinal path.
/// </summary>
public sealed class DirectoryPackageSource : IPackageSource
{
    private readonly string _root;

    public DirectoryPackageSource(string rootDirectory)
    {
        _root = Path.GetFullPath(rootDirectory);
        if (!Directory.Exists(_root))
        {
            throw new DirectoryNotFoundException($"Package directory '{rootDirectory}' does not exist.");
        }
    }

    public IReadOnlyList<PackageFileEntry> ListFiles()
    {
        var entries = new List<PackageFileEntry>();
        Walk(new DirectoryInfo(_root), string.Empty, entries);
        entries.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
        return entries;
    }

    public byte[] ReadFile(string path, long maxBytes)
    {
        var full = Path.GetFullPath(Path.Combine(_root, path));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Path '{path}' leaves the package root.");
        }

        var info = new FileInfo(full);
        if (info.LinkTarget is not null || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new InvalidOperationException($"'{path}' is a link and is never read.");
        }

        if (info.Length > maxBytes)
        {
            throw new PackageFileTooLargeException(path, info.Length, maxBytes);
        }

        return File.ReadAllBytes(full);
    }

    private static void Walk(DirectoryInfo directory, string prefix, List<PackageFileEntry> entries)
    {
        foreach (var info in directory.EnumerateFileSystemInfos())
        {
            var relative = prefix + info.Name;
            var isLink = info.LinkTarget is not null || info.Attributes.HasFlag(FileAttributes.ReparsePoint);
            if (info is DirectoryInfo child)
            {
                if (isLink)
                {
                    entries.Add(new PackageFileEntry(relative, 0, IsLink: true));
                }
                else
                {
                    Walk(child, relative + "/", entries);
                }
            }
            else if (info is FileInfo file)
            {
                entries.Add(new PackageFileEntry(relative, isLink ? 0 : file.Length, isLink));
            }
        }
    }
}

/// <summary>An in-memory package, for tests and for tools that build a package before writing it.</summary>
public sealed class InMemoryPackageSource : IPackageSource
{
    private readonly SortedDictionary<string, (byte[] Bytes, bool IsLink)> _files = new(StringComparer.Ordinal);

    public InMemoryPackageSource Add(string path, byte[] bytes, bool isLink = false)
    {
        _files[path] = (bytes, isLink);
        return this;
    }

    public InMemoryPackageSource Add(string path, string utf8Text) => Add(path, new System.Text.UTF8Encoding(false).GetBytes(utf8Text));

    public InMemoryPackageSource Remove(string path)
    {
        _files.Remove(path);
        return this;
    }

    public bool Contains(string path) => _files.ContainsKey(path);

    public IReadOnlyList<PackageFileEntry> ListFiles() =>
        _files.Select(f => new PackageFileEntry(f.Key, f.Value.Bytes.LongLength, f.Value.IsLink)).ToList();

    public byte[] ReadFile(string path, long maxBytes)
    {
        if (!_files.TryGetValue(path, out var file) || file.IsLink)
        {
            throw new FileNotFoundException($"'{path}' is not a readable file of the package.", path);
        }

        return file.Bytes.LongLength > maxBytes
            ? throw new PackageFileTooLargeException(path, file.Bytes.LongLength, maxBytes)
            : file.Bytes;
    }
}

/// <summary>A sub-directory of another source presented as a package root (used by discovery).</summary>
public sealed class SubTreePackageSource(IPackageSource parent, string prefix) : IPackageSource
{
    private readonly string _prefix = prefix.Length == 0 || prefix.EndsWith('/') ? prefix : prefix + "/";

    public IReadOnlyList<PackageFileEntry> ListFiles() =>
        parent.ListFiles()
            .Where(e => e.Path.StartsWith(_prefix, StringComparison.Ordinal))
            .Select(e => e with { Path = e.Path[_prefix.Length..] })
            .ToList();

    public byte[] ReadFile(string path, long maxBytes) => parent.ReadFile(_prefix + path, maxBytes);
}
