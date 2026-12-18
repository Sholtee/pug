/********************************************************************************
* ComposedTemplate.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Contains composition diagnostics, imports, and dependencies, with tokens whenever content is available.
    /// </summary>
    internal sealed class ComposedTemplate
    (
        IReadOnlyList<Token>? tokens,
        IReadOnlyCollection<NameSyntax> usings,
        IReadOnlyList<Diagnostic> diagnostics,
        IReadOnlyCollection<TemplateReference> dependencies,
        DoctypeToken? declaredDoctype = null
    )
    {
        /// <summary>
        /// Gets the effective tokens, or <see langword="null"/> when composition cannot produce usable parser input.
        /// </summary>
        /// <remarks>
        /// Unresolved composition directives are not exposed as parser input. When tokens are unavailable,
        /// <see cref="Diagnostics"/> and <see cref="Dependencies"/> still retain the collected failure information.
        /// Non-null tokens may contain diagnosed lexer or composition damage, so availability does not imply <see cref="IsValid"/>.
        /// </remarks>
        public IReadOnlyList<Token>? Tokens { get; } = tokens;

        /// <summary>
        /// Gets the effective document's explicit doctype, or <see langword="null"/> when none is known.
        /// </summary>
        /// <remarks>
        /// A known declaration remains available when composition fails. Absence does not imply a document mode.
        /// </remarks>
        public DoctypeToken? DeclaredDoctype { get; } = declaredDoctype;

        /// <summary>
        /// Gets the distinct normalized namespaces collected during composition.
        /// </summary>
        /// <remarks>
        /// If composition fails, the result retains the imports collected before the failure.
        /// A caller includes these imports only when it accepts the fragment's tokens.
        /// </remarks>
        public IReadOnlyCollection<NameSyntax> Usings { get; } = usings;

        /// <summary>
        /// Gets the diagnostics collected during this composition, in discovery order.
        /// </summary>
        public IReadOnlyList<Diagnostic> Diagnostics { get; } = diagnostics;

        /// <summary>
        /// Gets the source references encountered during composition, including the entry source and any missing sources.
        /// </summary>
        /// <remarks>Dependencies remain available when composition fails.</remarks>
        public IReadOnlyCollection<TemplateReference> Dependencies { get; } = dependencies;

        /// <summary>
        /// Gets whether composition produced complete tokens without errors. Warnings do not invalidate a template.
        /// </summary>
        [MemberNotNullWhen(true, nameof(Tokens))]
        public bool IsValid { get; } = tokens is not null && !diagnostics.Any(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
    }
}
