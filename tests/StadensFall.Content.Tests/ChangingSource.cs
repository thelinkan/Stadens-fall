using StadensFall.Content.Packaging;

namespace StadensFall.Content.Tests;

/// <summary>
/// A package source whose file changes after it was first read: the second and every later read of <paramref name="path"/> returns <paramref name="later"/> (a time-of-check to
/// time-of-use test double, M01 post-gate review 2026-12-30, finding 4).
/// </summary>
internal sealed class ChangingSource(IPackageSource inner, string path, byte[] later) : IPackageSource
{
    private readonly Dictionary<string, int> _reads = new(StringComparer.Ordinal);

    public int ReadsOf(string file) => _reads.GetValueOrDefault(file);

    public IReadOnlyList<PackageFileEntry> ListFiles() => inner.ListFiles();

    public byte[] ReadFile(string file, long maxBytes)
    {
        var count = _reads.GetValueOrDefault(file) + 1;
        _reads[file] = count;
        return file == path && count > 1 ? later : inner.ReadFile(file, maxBytes);
    }
}
