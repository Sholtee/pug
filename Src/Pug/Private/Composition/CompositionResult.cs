/********************************************************************************
* CompositionResult.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;

namespace Pug.Composition
{
    using Exceptions;

    /// <summary>
    /// Contains a composed template or a source error, together with the dependencies encountered during composition.
    /// </summary>
    /// <param name="template">The composed template on success; otherwise, <see langword="null"/>.</param>
    /// <param name="exception">The source error on failure; otherwise, <see langword="null"/>.</param>
    /// <param name="dependencies">The source references encountered during composition, including those encountered before a failure.</param>
    internal readonly struct CompositionResult(ComposedTemplate? template, SourceException? exception, IReadOnlyCollection<TemplateReference> dependencies)
    {
        /// <summary>
        /// Gets the source error that prevented composition, or <see langword="null"/> when composition succeeded.
        /// </summary>
        public SourceException? Exception { get; } = exception;

        /// <summary>
        /// Gets the source references encountered during composition, including the entry source and any missing sources.
        /// </summary>
        /// <remarks>
        /// Dependencies remain available when composition fails.
        /// </remarks>
        public IReadOnlyCollection<TemplateReference> Dependencies { get; } = dependencies;

        /// <summary>
        /// Gets whether composition succeeded without a source error.
        /// </summary>
        [MemberNotNullWhen(false, nameof(Exception))]
        public bool IsValid => Exception is null;

        /// <summary>
        /// Gets the successfully composed template.
        /// </summary>
        /// <exception cref="SourceException">Composition failed. The stored <see cref="Exception"/> is rethrown with its original stack trace preserved.</exception>
        public ComposedTemplate Template
        {
            get
            {
                if (Exception is { } exception)
                    ExceptionDispatchInfo.Capture(exception).Throw();

                return template!.Value;
            }
        }
    }
}
