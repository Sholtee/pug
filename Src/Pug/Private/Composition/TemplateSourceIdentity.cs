/********************************************************************************
* TemplateSourceIdentity.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

namespace Pug.Composition
{
    /// <summary>
    /// Identifies a source by its normalized full path, or by instance for anonymous sources.
    /// </summary>
    /// <remarks>
    /// Path comparison is case-insensitive on Windows and case-sensitive elsewhere.
    /// File-system aliases such as symbolic links, junctions, and hard links are not resolved.
    /// </remarks>
    internal readonly struct TemplateSourceIdentity(string? filePath) : IEquatable<TemplateSourceIdentity>
    {
        private static readonly StringComparer s_filePathComparer = Path.DirectorySeparatorChar is '\\'
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        public TemplateSourceIdentity(SourceDocument? document) : this(document?.FilePath)
        {
        }

        public string? FilePath { get; } = filePath is { Length: > 0 }
            ? Path.GetFullPath(filePath)
            : null;

        public bool Equals(TemplateSourceIdentity other) =>
            FilePath is { } path &&
            other.FilePath is { } otherPath &&
            s_filePathComparer.Equals(path, otherPath);

        public override bool Equals(object? obj) => obj is TemplateSourceIdentity other && Equals(other);

        public override int GetHashCode() => FilePath is { } path
            ? s_filePathComparer.GetHashCode(path)
            : 0;
    }
}
