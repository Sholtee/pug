/********************************************************************************
* CompositionRequest.cs                                                        *
*                                                                               *
* Author: OpenAI                                                                *
********************************************************************************/
using System;
using System.IO;
using System.Threading;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Identifies one source within a composition and carries the traversal's shared state.
    /// </summary>
    /// <remarks>
    /// Create a request for each top-level composition and derive nested requests with ForReference.
    /// Copies share the diagnostic bag and validator and must not be used concurrently.
    /// A named entry uses either a document or a file path. A reader may also supply anonymous entry text.
    /// A supplied reader remains caller-owned. Without a reader, the factory opens the named entry.
    /// The default value is unsupported; internal callers must supply a diagnostic bag.
    /// </remarks>
    internal readonly struct CompositionRequest(DiagnosticBag diagnostics)
    {
        /// <summary>
        /// Derives a referenced-source request while retaining this traversal's shared state.
        /// </summary>
        public CompositionRequest ForReference(ValueToken<string> reference) => this with
        {
            Document = null,
            FilePath = reference.Value,
            SourceReader = null,
            Reference = reference
        };

        /// <summary>
        /// Reports source-access failures at the requesting directive, or at the start of an entry document.
        /// </summary>
        public void ReportSourceResolutionFailure(SourceDocument? document)
        {
            (DiagnosticCode code, string messageFormat) = Reference switch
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
                    Reference?.Value ?? Path.GetFileName(document?.FilePath ?? FilePath)
                ),
                Reference?.SourceSpan.Start ?? new SourceLocation(1, 1),
                Reference is null ? document : Reference.SourceSpan.Document
            );
        }

        /// <summary>
        /// Resolves this source's identity without opening a reader, so cache lookups can precede source I/O.
        /// </summary>
        public bool TryResolveSource(out TemplateReference source)
        {
            if (FilePath is not { } filePath)
            {
                source = new TemplateReference(Document);
                return true;
            }

            source = default;

            try
            {
                // Normalize references before source identity and cache lookup; entry paths stay exact.
                if (Reference is not null && !Path.HasExtension(filePath))
                    filePath += ".pug";

                if (!Path.IsPathRooted(filePath) && Reference is not null)
                {
                    if (Reference.SourceSpan.Document?.FilePath is not { } referringPath)
                    {
                        ReportSourceResolutionFailure(null);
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

                source = new TemplateReference
                (
                    new SourceDocument
                    (
                        Path.GetFileName(filePath),
                        Path.GetFullPath(filePath)
                    ),
                    Reference is IncludePathToken || Reference is IncludeToken && Path.GetExtension(filePath) is not ".pug"
                );

                return true;
            }
            catch (Exception)
            {
                ReportSourceResolutionFailure(null);
                return false;
            }
        }

        public SourceDocument? Document { get; init; }

        public string? FilePath { get; init; }

        public TextReader? SourceReader { get; init; }

        public DiagnosticBag Diagnostics { get; } = diagnostics;

        public CancellationToken CancellationToken { get; init; }

        public ReferenceValidator ReferenceValidator { get; } = new(diagnostics);

        public ValueToken<string>? Reference { get; private init; }
    }
}
