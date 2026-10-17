/********************************************************************************
* CompositionResult.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Composition
{
    /// <summary>
    /// Contains composition diagnostics, encountered dependencies, and a complete template only on success.
    /// </summary>
    /// <param name="template">The composed template on success; otherwise, <see langword="null"/>.</param>
    /// <param name="diagnostics">The diagnostics collected during this composition.</param>
    /// <param name="dependencies">The source references encountered during composition, including those encountered before a failure.</param>
    internal readonly struct CompositionResult(ComposedTemplate? template, IReadOnlyList<SourceDiagnostic> diagnostics, IReadOnlyCollection<TemplateReference> dependencies)
    {
        /// <summary>
        /// Gets the successfully composed template, or <see langword="null"/> when composition failed.
        /// </summary>
        public ComposedTemplate? Template { get; } = template;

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
        /// Gets whether composition produced a complete template without errors.
        /// </summary>
        public bool IsValid => Template.HasValue;
    }
}
