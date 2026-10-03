/********************************************************************************
* TemplateSourceLoader.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Threading;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;
    using Properties;

    /// <summary>
    /// Resolves template sources, opens their readers, and caches successful zero-offset tokenization.
    /// </summary>
    /// <remarks>
    internal sealed class TemplateSourceLoader(TemplateTokenizationCache tokenizationCache, Func<SourceDocument, TextReader> sourceFactory, CancellationToken cancellationToken)
    {
        /// <summary>
        /// Reports entry-source failures at the start of the document because there is no referring directive.
        /// </summary>
        private static SourceException CreateEntrySourceResolutionException(Exception exception, string filePath, SourceDocument? document) => new
        (
            string.Format(Resources.Culture, Resources.TemplateComposer_SourceResolutionFailed, Path.GetFileName(filePath)),
            new SourceLocation(1, 1),
            document,
            exception
        );

        /// <summary>
        /// Reports a referenced-source failure at the include or extends directive that requested it.
        /// </summary>
        private static SourceException CreateReferencedSourceResolutionException(Exception exception, ValueToken<string> reference) => new
        (
            string.Format
            (
                Resources.Culture,
                reference switch
                {
                    ExtendsToken => Resources.TemplateTokenReader_ExtendsSourceResolutionFailed,
                    IncludeToken or IncludePathToken => Resources.TemplateTokenReader_IncludeSourceResolutionFailed,
                    _ => throw new ArgumentOutOfRangeException(nameof(reference))
                },
                reference.Value
            ),
            reference.SourceSpan.Start,
            reference.SourceSpan.Document,
            exception
        );

        /// <summary>
        /// Resolves a source identity without opening a reader, so cache lookups can precede source I/O.
        /// </summary>
        public static TemplateSource Resolve(string filePath, ValueToken<string>? reference = null)
        {
            try
            {
                if (!Path.IsPathRooted(filePath) && reference is not null)
                    filePath = Path.Combine
                    (
                        Path.GetDirectoryName
                        (
                            Path.GetFullPath(reference.SourceSpan.Document?.FilePath ?? throw new InvalidOperationException(Resources.TemplateTokenReader_MissingReferringPath))
                        ),
                        filePath
                    );

                SourceDocument document = new(Path.GetFileName(filePath), Path.GetFullPath(filePath));

                return new TemplateSource(document);
            }
            catch (Exception exception) when (exception is not (SourceException or OperationCanceledException))
            {
                throw reference is null
                    ? CreateEntrySourceResolutionException(exception, filePath, null)
                    : CreateReferencedSourceResolutionException(exception, reference);
            }
        }

        /// <summary>
        /// Opens a resolved source and transfers ownership of the returned reader to the caller.
        /// </summary>
        /// <remarks>
        /// Disposing the returned reader also closes the factory's reader.
        /// </remarks>
        public SourceReader Open(TemplateSource source, ValueToken<string>? reference)
        {
            try
            {
                return new SourceReader(sourceFactory(source.Document!), source.Document);
            }
            catch (Exception exception) when (exception is not (SourceException or OperationCanceledException))
            {
                throw reference is null
                    ? CreateEntrySourceResolutionException(exception, source.Identity.FilePath!, source.Document)
                    : CreateReferencedSourceResolutionException(exception, reference);
            }
        }

        /// <summary>
        /// Eagerly tokenizes a source at zero indentation and extracts its preamble.
        /// </summary>
        /// <param name="source">The resolved source identity and diagnostic document.</param>
        /// <param name="entryReader">An optional caller-owned entry reader, which is left open even on failure.</param>
        /// <param name="reference">The referring directive, or <see langword="null" /> for an entry template.</param>
        public TokenizedTemplate Tokenize(TemplateSource source, TextReader? entryReader, KeywordValueToken? reference)
        {
            if (reference is not null && tokenizationCache.FindSource(source) is { } cached)
                return cached;

            using SourceReader reader = entryReader is null
                ? Open(source, reference)
                : new SourceReader(entryReader, source.Document, leaveOpen: true);

            TokenizedTemplate result = TokenizedTemplate.Create(reader, cancellationToken);

            if (reference is not null)
                tokenizationCache.StoreSource(source, result);

            return result;
        }
    }
}
