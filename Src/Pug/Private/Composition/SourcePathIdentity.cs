/********************************************************************************
* SourcePathIdentity.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

namespace Pug.Composition
{
    /// <summary>
    /// Represents a normalized full path, or an empty value when no physical path is available.
    /// </summary>
    /// <remarks>
    /// Path comparison is case-insensitive on Windows and case-sensitive elsewhere.
    /// File-system aliases such as symbolic links, junctions, and hard links are not resolved.
    /// Empty values compare equal but do not identify anonymous source content.
    /// </remarks>
    internal readonly struct SourcePathIdentity(string? filePath) : IEquatable<SourcePathIdentity>
    {
        private static readonly StringComparer s_filePathComparer = Path.DirectorySeparatorChar is '\\'
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        public string? FilePath { get; } = filePath is { Length: > 0 }
            ? Path.GetFullPath(filePath)
            : null;

        public bool Equals(SourcePathIdentity other) => s_filePathComparer.Equals(FilePath, other.FilePath);

        public override bool Equals(object? obj) => obj is SourcePathIdentity other && Equals(other);

        public override int GetHashCode() => FilePath is { } path
            ? s_filePathComparer.GetHashCode(path)
            : 0;
    }
}
