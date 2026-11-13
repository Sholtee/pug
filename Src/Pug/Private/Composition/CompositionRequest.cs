/********************************************************************************
* CompositionRequest.cs                                                        *
*                                                                               *
* Author: OpenAI                                                                *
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
    /// Identifies an include, filtered include, or inheritance directive that can request a source.
    /// </summary>
    /// <remarks>A default directive is not a valid request origin.</remarks>
    internal readonly union CompositionDirective(IncludeToken, IncludePathToken, ExtendsToken)
    {
        /// <summary>
        /// Gets the directive's shared path and source information.
        /// </summary>
        public readonly ValueToken<string> Token => (ValueToken<string>) Value;
    }

    /// <summary>
    /// Carries one resolved template reference and the traversal's shared state.
    /// </summary>
    /// <remarks>
    /// Create a request for each top-level composition and derive nested requests with <see cref="TryForDirective"/>.
    /// </remarks>
    internal readonly struct CompositionRequest(TemplateReference source, DiagnosticBag diagnostics)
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
        public bool TryForDirective(CompositionDirective directive, out CompositionRequest request)
        {
            request = default;

            try
            {
                string filePath = directive.Token.Value;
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
        /// Source-access failures are diagnosed at this request's origin; cancellation propagates to the caller.
        /// </remarks>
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
        /// Gets the resolved source's diagnostic document, physical identity, and template or literal usage.
        /// </summary>
        /// <remarks>The reference is present even when an entry has no document or physical path.</remarks>
        public TemplateReference Source { get; private init; } = source;

        /// <summary>
        /// Gets an optional caller-owned reader for the entry source.
        /// </summary>
        /// <remarks>
        /// Composition leaves this reader open. Derived requests clear it and use the source factory.
        /// </remarks>
        public TextReader? SourceReader { get; init; }

        /// <summary>
        /// Gets the diagnostic bag shared with the surrounding pipeline and all derived requests.
        /// </summary>
        public DiagnosticBag Diagnostics { get; } = diagnostics;

        /// <summary>
        /// Gets the cancellation token propagated throughout this composition's nested traversals.
        /// </summary>
        public CancellationToken CancellationToken { get; init; }

        /// <summary>
        /// Gets the validator for this top-level composition's active reference chain.
        /// </summary>
        /// <remarks>Derived requests share this instance.</remarks>
        public ReferenceValidator ReferenceValidator { get; } = new(diagnostics);

        /// <summary>
        /// Gets the include or extends directive that requested this source; null for an entry request.
        /// </summary>
        public CompositionDirective? Directive { get; private init; }
    }
}
