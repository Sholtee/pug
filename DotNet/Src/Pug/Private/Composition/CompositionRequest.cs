/********************************************************************************
* CompositionRequest.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Carries one resolved template reference and the traversal's shared state.
    /// </summary>
    /// <remarks>
    /// Create a request for each top-level composition and derive nested requests with <see cref="TryForDirective"/>.
    /// Derived requests share diagnostics and reference validation; they must not run concurrently.
    /// </remarks>
    /// <param name="Source">The resolved source's diagnostic document, physical identity, and template or literal usage.</param>
    /// <param name="Diagnostics">The diagnostic bag shared with the surrounding pipeline and all derived requests.</param>
    /// <param name="SourceReader">An optional caller-owned entry reader, left open by composition and cleared in derived requests.</param>
    /// <param name="Directive">The include or extends directive requesting this source; null for an entry request.</param>
    /// <param name="CancellationToken">The cancellation token propagated throughout nested traversals.</param>
    internal sealed record CompositionRequest
    (
        TemplateReference Source,
        DiagnosticBag Diagnostics,
        TextReader? SourceReader = null,
        CompositionDirective? Directive = null,
        CancellationToken CancellationToken = default
    )
    {
        /// <summary>
        /// Reports source-access failures at the requesting directive, or at the start of an entry document.
        /// </summary>
        private void ReportSourceResolutionFailure(CompositionDirective? directive, SourceDocument? document)
        {
            ValueToken<string>? token = directive?.Token;
            (DiagnosticCode code, string messageFormat) = token switch
            {
                null =>
                (
                    DiagnosticCode.SourceResolutionFailed,
                    Resources.TemplateComposer_SourceResolutionFailed
                ),
                ExtendsToken =>
                (
                    DiagnosticCode.ExtendsSourceResolutionFailed,
                    Resources.TemplateTokenReader_ExtendsSourceResolutionFailed
                ),
                _ =>
                (
                    DiagnosticCode.IncludeSourceResolutionFailed,
                    Resources.TemplateTokenReader_IncludeSourceResolutionFailed
                )
            };

            Diagnostics.AddCompositionError
            (
                code,
                string.Format
                (
                    Resources.Culture,
                    messageFormat,
                    token?.Value ?? Path.GetFileName(document?.FilePath)
                ),
                token?.SourceSpan.Start ?? new SourceLocation(1, 1),
                token is null ? document : token.SourceSpan.Document
            );
        }

        /// <summary>
        /// Resolves a referenced source without opening a reader and retains this traversal's shared state.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the path resolves. Before returning <see langword="false"/>,
        /// the method records a resolution error in <see cref="Diagnostics"/> at the directive's location.
        /// </returns>
        public bool TryForDirective(CompositionDirective directive, [NotNullWhen(true)] out CompositionRequest? request)
        {
            request = null;

            try
            {
                string filePath = directive.Token.Value.Replace('\\', Path.DirectorySeparatorChar);
                if (!Path.HasExtension(filePath))
                    filePath += ".pug";

                if (!Path.IsPathRooted(filePath))
                {
                    if (directive.Token.SourceSpan.Document?.FilePath is not { } referringPath)
                    {
                        ReportSourceResolutionFailure(directive, null);
                        return false;
                    }

                    filePath = Path.Combine
                    (
                        Path.GetDirectoryName
                        (
                            Path.GetFullPath(referringPath)
                        ),
                        filePath
                    );
                }

                request = this with
                {
                    Source = new TemplateReference
                    (
                        new SourceDocument
                        (
                            Path.GetFileName(filePath),
                            Path.GetFullPath(filePath)
                        ),
                        directive is IncludePathToken || directive is IncludeToken && Path.GetExtension(filePath) is not ".pug"
                    ),
                    SourceReader = null,
                    Directive = directive
                };

                return true;
            }
            catch (Exception)
            {
                ReportSourceResolutionFailure(directive, null);
                return false;
            }
        }

        /// <summary>
        /// Opens this source on demand and returns a reader owned by the caller.
        /// </summary>
        /// <remarks>
        /// Dispose the returned reader after use. It closes factory-opened readers and leaves a supplied reader open.
        /// Cancellation propagates to the caller.
        /// </remarks>
        /// <returns>
        /// <see langword="true"/> if a reader is available. Before returning <see langword="false"/>,
        /// the method records a source access error in <see cref="Diagnostics"/> at the requesting
        /// directive or at the start of the entry document.
        /// </returns>
        public bool TryOpenSource(Func<SourceDocument, TextReader> sourceFactory, [NotNullWhen(true)] out SourceReader? reader)
        {
            if (SourceReader is { } sourceReader)
            {
                reader = new SourceReader(sourceReader, Source.Document, leaveOpen: true);
                return true;
            }

            try
            {
                reader = new SourceReader
                (
                    sourceFactory(Source.Document!),
                    Source.Document
                );
                return true;
            }
            // The factory may capture a cancellation token even though its signature has none.
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                ReportSourceResolutionFailure(Directive, Source.Document);
                reader = null;
                return false;
            }
        }

        /// <summary>
        /// Gets the validator for this top-level composition's active reference chain.
        /// </summary>
        /// <remarks>Derived requests share this instance.</remarks>
        public ReferenceValidator ReferenceValidator { get; } = new(Diagnostics);
    }
}
