/********************************************************************************
* ResolvedTemplateSource.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Owns a resolved Pug template source and its canonical identity.
    /// </summary>
    internal sealed class ResolvedTemplateSource(TextReader source, SourceDocument? document, bool leaveOpen = false) : IDisposable
    {
        /// <summary>
        /// Gets the canonical source identity.
        /// </summary>
        public TemplateSourceIdentity Identity { get; } = new(document);

        /// <summary>
        /// Gets the reader containing the template source.
        /// </summary>
        public SourceReader Reader { get; } = new(source, document, leaveOpen: leaveOpen);

        /// <inheritdoc />
        public void Dispose() => Reader.Dispose();
    }
}
