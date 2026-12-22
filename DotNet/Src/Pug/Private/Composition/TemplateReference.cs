/********************************************************************************
* TemplateReference.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Composition
{
    /// <summary>
    /// Associates a resolved template identity with its diagnostic document and composition usage.
    /// </summary>
    /// <param name="document">The diagnostic document associated with the source, if any.</param>
    /// <param name="isLiteral">Whether the source is included as literal text rather than parsed as Pug.</param>
    /// <remarks>
    /// <see cref="IsLiteral"/> describes how the source is referenced, rather than its file type.
    /// The same physical source can be used as both literal text and Pug. Equality therefore combines
    /// the normalized source identity with this flag so dependency tracking retains both usage kinds.
    /// References without physical paths compare equal when their usage flags match, but do not
    /// identify anonymous source content and are excluded from physical dependency tracking and caching.
    /// </remarks>
    internal readonly struct TemplateReference(SourceDocument? document, bool isLiteral = false) : IEquatable<TemplateReference>
    {
        public SourceDocument? Document { get; } = document;

        public bool IsLiteral { get; } = isLiteral;

        public SourcePathIdentity Identity { get; } = new(document?.FilePath);

        public bool Equals(TemplateReference other) => Identity.Equals(other.Identity) && IsLiteral == other.IsLiteral;

        public override bool Equals(object? obj) => obj is TemplateReference other && Equals(other);

        public override int GetHashCode() => Identity.GetHashCode() ^ IsLiteral.GetHashCode();
    }
}
