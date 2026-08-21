/********************************************************************************
* ResolvedTemplateSource.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Owns a resolved Pug template source and its canonical identity.
    /// </summary>
    /// <param name="identity">The canonical source identity.</param>
    /// <param name="reader">The reader containing the template source.</param>
    internal sealed class ResolvedTemplateSource(TemplateSourceIdentity identity, SourceReader reader) : IDisposable
    {
        /// <summary>
        /// Gets the canonical source identity.
        /// </summary>
        public TemplateSourceIdentity Identity { get; } = identity;

        /// <summary>
        /// Gets the reader containing the template source.
        /// </summary>
        public SourceReader Reader { get; } = reader;

        /// <inheritdoc />
        public void Dispose() => Reader.Dispose();
    }
}
