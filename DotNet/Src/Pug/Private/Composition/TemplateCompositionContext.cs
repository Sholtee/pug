/********************************************************************************
* TemplateCompositionContext.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Owns the reusable configuration, lexer, and cache shared by independent source compositions.
    /// </summary>
    /// <remarks>
    /// Referenced tokens and completed fragments share the source snapshot's lifetime.
    /// All referenced sources, including literal includes, must remain stable for that lifetime.
    /// Independent compositions may share the context with separate requests, diagnostic bags, and readers.
    /// The source factory must support concurrent calls and return independently owned readers.
    /// </remarks>
    internal sealed class TemplateCompositionContext(Func<SourceDocument, TextReader> sourceFactory, CSharpParseOptions parseOptions, int maxInheritanceExpansionTokens = CodeGenerationOptions.DefaultMaxInheritanceExpansionTokens)
    {
        /// <summary>
        /// Gets the factory used to open sources that must be read.
        /// </summary>
        public Func<SourceDocument, TextReader> SourceFactory { get; } = sourceFactory;

        /// <summary>
        /// Gets the immutable C# options shared by composition and compilation.
        /// </summary>
        public CSharpParseOptions ParseOptions { get; } = parseOptions;

        /// <summary>
        /// Gets the token budget for block operations in each inheritance chain.
        /// </summary>
        public int MaxInheritanceExpansionTokens { get; } = maxInheritanceExpansionTokens;

        /// <summary>
        /// Gets the configured lexer shared by independent composition workers.
        /// </summary>
        public Lexer Lexer { get; } = new(parseOptions);

        /// <summary>
        /// Gets the source and fragment cache shared for this context's lifetime.
        /// </summary>
        public TemplateCompositionCache Cache { get; } = new();
    }
}
