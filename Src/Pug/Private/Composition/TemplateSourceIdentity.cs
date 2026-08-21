/********************************************************************************
* TemplateSourceIdentity.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace Pug.Composition
{
    /// <summary>
    /// Identifies one resolved template source during composition.
    /// </summary>
    /// <remarks>
    /// File-backed identities compare the absolute paths produced by <see cref="Path.GetFullPath(string)"/>.
    /// The comparison is case-insensitive on Windows and case-sensitive on other platforms. File-system
    /// aliases such as symbolic links, junctions, bind mounts, and hard links are not resolved.
    /// </remarks>
    /// <param name="filePath">The source file path. A <see langword="null"/> or empty value creates an anonymous identity.</param>
    internal sealed class TemplateSourceIdentity(string? filePath) : IEquatable<TemplateSourceIdentity>
    {
        private static readonly StringComparer s_filePathComparer = Path.DirectorySeparatorChar is '\\'
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        /// <summary>
        /// Creates an identity from a source document.
        /// </summary>
        /// <param name="document">The source document, if known. A document without a file path creates an anonymous identity.</param>
        public TemplateSourceIdentity(SourceDocument? document) : this(document?.FilePath)
        {
        }

        /// <summary>
        /// Gets the absolute, lexically normalized file path, or <see langword="null"/> for an anonymous identity.
        /// </summary>
        public string? FilePath { get; } = filePath is { Length: > 0 }
            ? Path.GetFullPath(filePath)
            : null;

        /// <inheritdoc />
        public bool Equals(TemplateSourceIdentity? other) => ReferenceEquals(this, other) ||
        (
            FilePath is { } filePath &&
            other?.FilePath is { } otherFilePath &&
            s_filePathComparer.Equals(filePath, otherFilePath)
        );

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as TemplateSourceIdentity);

        /// <inheritdoc />
        public override int GetHashCode() => FilePath is { } filePath
            ? s_filePathComparer.GetHashCode(filePath)
            : RuntimeHelpers.GetHashCode(this);
    }
}
