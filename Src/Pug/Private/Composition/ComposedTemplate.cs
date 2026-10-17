/********************************************************************************
* ComposedTemplate.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Contains composition diagnostics and dependencies, with complete tokens and namespace imports on success.
    /// </summary>
    internal readonly struct ComposedTemplate(IReadOnlyList<Token>? tokens, IReadOnlyCollection<NameSyntax> usings, IReadOnlyList<SourceDiagnostic> diagnostics, IReadOnlyCollection<TemplateReference> dependencies)
    {
        /// <summary>
        /// Gets the complete effective tokens, or <see langword="null"/> when composition failed.
        /// </summary>
        /// <remarks>A complete stream ends with exactly one end-of-source token from the entry template.</remarks>
        public IReadOnlyList<Token>? Tokens { get; } = tokens;

        /// <summary>
        /// Gets the distinct normalized namespaces collected during composition.
        /// </summary>
        public IReadOnlyCollection<NameSyntax> Usings { get; } = usings;

        /// <summary>
        /// Gets the diagnostics collected during this composition, in discovery order.
        /// </summary>
        public IReadOnlyList<SourceDiagnostic> Diagnostics { get; } = diagnostics;

        /// <summary>
        /// Gets the source references encountered during composition, including the entry source and any missing sources.
        /// </summary>
        /// <remarks>Dependencies remain available when composition fails.</remarks>
        public IReadOnlyCollection<TemplateReference> Dependencies { get; } = dependencies;

        /// <summary>
        /// Gets whether composition produced complete tokens without errors. Warnings do not invalidate a template.
        /// </summary>
        [MemberNotNullWhen(true, nameof(Tokens))]
        public bool IsValid => Tokens is not null;
    }
}
