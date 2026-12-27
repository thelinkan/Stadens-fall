using System.Security.Cryptography;

namespace StadensFall.Content.Packaging;

/// <summary>One file of a package as found by a source. <see cref="Path"/> is the raw package-relative path, validated by the loader.</summary>
/// <param name="Path">Package-relative path using '/' as separator.</param>
/// <param name="Length">Size in bytes.</param>
/// <param name="IsLink">True for a symbolic link or reparse point (never followed, contracts rule 4).</param>
public sealed record PackageFileEntry(string Path, long Length, bool IsLink = false);

/// <summary>
/// A read-only view of the relative paths and bytes of one package (content contracts section 1). The loader never depends on the container:
/// a directory is the first implementation (OD-05 defers the distribution container).
/// </summary>
public interface IPackageSource
{
    /// <summary>All files of the package, sorted by path (ordinal). A source must not follow links.</summary>
    IReadOnlyList<PackageFileEntry> ListFiles();

    /// <summary>
    /// Reads a file that <see cref="ListFiles"/> returned. Reads at most <paramref name="maxBytes"/>: a larger file throws
    /// <see cref="PackageFileTooLargeException"/> before its content is read.
    /// </summary>
    byte[] ReadFile(string path, long maxBytes);
}

/// <summary>A file exceeds the size that the caller allows (SFC-FILE-004).</summary>
public sealed class PackageFileTooLargeException(string path, long length, long maxBytes)
    : Exception($"File '{path}' has {length} bytes, more than the limit of {maxBytes} bytes.")
{
    public string Path { get; } = path;

    public long Length { get; } = length;

    public long MaxBytes { get; } = maxBytes;
}

/// <summary>SHA-256 helper for integrity (contracts section 4.5): 64 lowercase hexadecimal digits.</summary>
public static class Sha256Hex
{
    public static string Of(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
