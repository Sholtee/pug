/********************************************************************************
* TemplateSourceIdentity.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace Pug.Internals
{
    /// <summary>
    /// Identifies one resolved template source during composition.
    /// </summary>
    internal sealed class TemplateSourceIdentity(string? filePath) : IEquatable<TemplateSourceIdentity>
    {
        private static readonly StringComparer s_filePathComparer = Path.DirectorySeparatorChar is '\\'
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        /// <summary>
        /// Gets the canonical file path represented by this identity, if any.
        /// </summary>
        public string? FilePath { get; } = filePath;

        /// <summary>
        /// Creates an identity for a source document.
        /// </summary>
        /// <param name="document">The source document, if known.</param>
        /// <returns>A file identity when the document has a path; otherwise, a unique anonymous identity.</returns>
        public static TemplateSourceIdentity FromDocument(SourceDocument? document) => document?.FilePath is { } filePath
            ? FromFilePath(filePath)
            : new TemplateSourceIdentity(null);

        /// <summary>
        /// Creates an identity from a physical file path.
        /// </summary>
        /// <param name="filePath">The physical file path.</param>
        /// <returns>The canonical file identity.</returns>
        public static TemplateSourceIdentity FromFilePath(string filePath) => new(Path.GetFullPath(filePath));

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
