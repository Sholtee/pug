/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;
    using Properties;

    /// <summary>
    /// Resolves template inheritance and includes into a complete token sequence and namespace list.
    /// </summary>
    internal sealed class TemplateComposer(TemplateTokenizationCache tokenizationCache, Func<SourceDocument, TextReader> sourceFactory, Action<SourceDocument>? sourceObserved, CancellationToken cancellationToken)
    {
        #region Private
        /// <summary>
        /// Stores a completed fragment and the active reference context in which its traversal succeeded.
        /// </summary>
        /// <param name="Template">The completed fragment.</param>
        /// <param name="ReferenceContext">The active references immediately before the fragment was entered.</param>
        /// <example>
        /// If D extends B, B extends A, and B's replaceable block includes D, composing D can succeed because
        /// D replaces that include before expansion. The cached D fragment must not be reused later while B is
        /// active because traversing D's inheritance would then close the cycle B -&gt; A -&gt; D -&gt; B.
        /// </example>
        private sealed record CachedFragment(ComposedTemplate Template, IReadOnlyList<TemplateSourceIdentity> ReferenceContext)
        {
            /// <summary>
            /// Determines whether this fragment was completed with the current active reference context.
            /// </summary>
            public bool CanReuse(IReadOnlyList<TemplateSource> references)
            {
                if (ReferenceContext.Count != references.Count)
                    return false;

                for (int index = 0; index < references.Count; index++)
                {
                    TemplateSourceIdentity
                        cachedIdentity = ReferenceContext[index],
                        activeIdentity = references[index].Identity;

                    if (cachedIdentity.FilePath is null ? activeIdentity.FilePath is not null : !cachedIdentity.Equals(activeIdentity))
                        return false;
                }

                return true;
            }
        }

        private readonly Dictionary<TemplateCacheKey, CachedFragment> _fragments = [];

        private readonly KeyedList<TemplateSourceIdentity, TemplateSource> _references = new(static source => source.Identity);

        /// <summary>
        /// Appends unique namespace imports while preserving their source order.
        /// </summary>
        private static void AppendUsings(IEnumerable<NameSyntax> source, KeyedList<string, NameSyntax> output)
        {
            foreach (NameSyntax @using in source)
                if (!output.Contains(@using.ToFullString()))
                    output.Add(@using);
        }

        /// <summary>
        /// Creates a source exception for a failed entry-template resolution.
        /// </summary>
        private static SourceException CreateEntrySourceResolutionException(Exception exception, string filePath, SourceDocument? document) => new
        (
            string.Format(Resources.Culture, Resources.TemplateComposer_SourceResolutionFailed, Path.GetFileName(filePath)),
            new SourceLocation(1, 1),
            document,
            exception
        );

        /// <summary>
        /// Creates a source exception for a failed include or inheritance resolution.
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
        /// Observes a source and adds it to the active reference chain after checking for cycles.
        /// </summary>
        private void AddReference(TemplateSource source, KeywordValueToken? reference)
        {
            // Observe before validation/opening so failures retain dependency fingerprints.
            sourceObserved?.Invoke(source.Document!);

            if (_references.Contains(source.Identity))
                throw CreateCircularReferenceException(reference!, source);

            _references.Add(source);
        }

        /// <summary>
        /// Creates a source exception describing the active circular reference chain.
        /// </summary>
        private SourceException CreateCircularReferenceException(KeywordValueToken reference, TemplateSource source)
        {
            const string c_arrow = " -> ";

            StringBuilder referenceChain = new();

            for (int index = _references.IndexOfKey(source.Identity); index < _references.Count; index++)
            {
                if (referenceChain.Length > 0)
                    referenceChain.Append(c_arrow);

                TemplateSource referencedSource = _references[index];
                referenceChain.Append(referencedSource.Document?.Name ?? referencedSource.Identity.FilePath);
            }

            referenceChain
                .Append(c_arrow)
                .Append(source.Document?.Name ?? source.Identity.FilePath);

            return new SourceException
            (
                string.Format
                (
                    Resources.Culture,
                    Resources.TemplateTokenReader_CircularReference,
                    referenceChain
                ),
                reference.SourceSpan.Start,
                reference.SourceSpan.Document
            );
        }

        /// <summary>
        /// Applies inheritance at zero indentation before expanding surviving includes.
        /// </summary>
        private IReadOnlyList<Token> ComposeInheritance(TokenizedTemplate template, KeyedList<string, NameSyntax> usings)
        {
            InheritanceComposer composer = new();

            while (template.Extends is { } extends)
            {
                composer.AddLayer(template.Body);

                TemplateSource parent = ResolveSource(extends.Value, extends);

                AddReference(parent, extends);

                template = TokenizeSource(parent, null, extends);

                AppendUsings(template.Usings, usings);
            }

            return composer.Compose(template.Body);
        }

        /// <summary>
        /// Appends a filtered include as literal pipeless text.
        /// </summary>
        private void AppendLiteralInclude(IncludePathToken include, List<Token> output)
        {
            // Filtered includes provide literal content without lexing it as Pug.
            TemplateSource source = ResolveSource(include.Value, include);

            sourceObserved?.Invoke(source.Document!);

            using SourceReader reader = OpenSource(source, include);

            string content = reader.ReadUntil(0, []).ToString();

            output.Add
            (
                new StartPipelessTextToken
                {
                    SourceSpan = include.SourceSpan
                }
            );

            output.Add
            (
                new TextInterpolationToken
                {
                    SourceSpan = new(reader.Document, reader.Location, reader.Consume(content.Length)),
                    Expression = new CSharpSyntax<ExpressionSyntax>
                    (
                        SyntaxFactory.LiteralExpression
                        (
                            SyntaxKind.StringLiteralExpression,
                            SyntaxFactory.Literal(content)
                        ),
                        null
                    ),
                    MustEscape = true
                }
            );
        }

        /// <summary>
        /// Composes and appends a template include at its mounting indentation.
        /// </summary>
        private void AppendTemplateInclude(IncludeToken include, int indentationWidth, List<Token> output, KeyedList<string, NameSyntax> usings)
        {
            ComposedTemplate fragment = ComposeFragment
            (
                ResolveSource(include.Value, include),
                null,
                include
            );

            AppendUsings(fragment.Usings, usings);

            for (int tokenIndex = 0, tokenCount = fragment.Tokens.Count - 1; tokenIndex < tokenCount; tokenIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                output.Add(fragment.Tokens[tokenIndex].Rebase(indentationWidth));
            }
        }

        /// <summary>
        /// Appends effective tokens, inserting zero-offset include fragments at their current indentation.
        /// </summary>
        private void AppendTokens(IReadOnlyList<Token> tokens, List<Token> output, KeyedList<string, NameSyntax> usings)
        {
            for (int tokenIndex = 0, currentIndentationWidth = 0, tokenCount = tokens.Count; tokenIndex < tokenCount; tokenIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                Token token = tokens[tokenIndex];

                switch (token)
                {
                    case BlockToken block:
                        throw new SourceException(Resources.TemplateTokenReader_UnexpectedBlock, block.SourceSpan.Start, block.SourceSpan.Document);

                    case ExtendsToken extends:
                        throw new SourceException(Resources.TemplateTokenReader_InvalidExtends, extends.SourceSpan.Start, extends.SourceSpan.Document);

                    case IncludePathToken includePath:
                        AppendLiteralInclude(includePath, output);
                        continue;

                    case IncludeToken include:
                        AppendTemplateInclude(include, currentIndentationWidth, output, usings);
                        continue;

                    case IndentationToken indentation:
                        currentIndentationWidth = indentation.Width;
                        break;
                }

                output.Add(token);
            }
        }

        /// <summary>
        /// Composes one independent zero-offset fragment and publishes it only after success.
        /// </summary>
        private ComposedTemplate ComposeFragment(TemplateSource source, TextReader? entryReader, KeywordValueToken? reference)
        {
            TemplateCacheKey cacheKey = new(source);
            int referenceCheckpoint = _references.Count;

            if (reference is not null && _fragments.TryGetValue(cacheKey, out CachedFragment? cached) && cached.CanReuse(_references))
                return cached.Template;

            AddReference(source, reference);

            try
            {
                TokenizedTemplate template = TokenizeSource(source, entryReader, reference);

                KeyedList<string, NameSyntax> usings = new(static @using => @using.ToFullString(), StringComparer.Ordinal);

                AppendUsings(template.Usings, usings);

                List<Token> tokens = [];

                AppendTokens
                (
                    template.Extends is null
                        ? template.Body
                        : ComposeInheritance(template, usings),
                    tokens,
                    usings
                );

                ComposedTemplate result = new(tokens, usings);

                if (reference is not null)
                {
                    TemplateSourceIdentity[] referenceContext = new TemplateSourceIdentity[referenceCheckpoint];

                    for (int index = 0; index < referenceCheckpoint; index++)
                        referenceContext[index] = _references[index].Identity;

                    _fragments[cacheKey] = new CachedFragment(result, referenceContext);
                }

                return result;
            }
            finally
            {
                while (_references.Count > referenceCheckpoint)
                    _references.RemoveAt(_references.Count - 1);
            }
        }

        /// <summary>
        /// Resolves a source identity without opening its reader.
        /// </summary>
        private static TemplateSource ResolveSource(string filePath, ValueToken<string>? reference = null)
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
        /// Opens a resolved source and wraps failures with the available source context.
        /// </summary>
        private SourceReader OpenSource(TemplateSource source, ValueToken<string>? reference)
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
        /// Tokenizes a source at zero indentation and extracts its preamble.
        /// </summary>
        private TokenizedTemplate TokenizeSource(TemplateSource source, TextReader? entryReader, KeywordValueToken? reference)
        {
            if (reference is not null && tokenizationCache.FindSource(source) is { } cached)
                return cached;

            using SourceReader reader = entryReader is null
                ? OpenSource(source, reference)
                : new SourceReader(entryReader, source.Document, leaveOpen: true);

            TokenizedTemplate result = TokenizedTemplate.Create(reader, cancellationToken);

            if (reference is not null)
                tokenizationCache.StoreSource(source, result);

            return result;
        }
        #endregion

        /// <summary>
        /// Composes a physical entry template and closes all sources opened by the factory before returning.
        /// </summary>
        public static ComposedTemplate Compose
        (
            string filePath,
            Func<SourceDocument, TextReader> sourceFactory,
            CancellationToken cancellationToken = default
        )
        {
            TemplateComposer composer = new(new TemplateTokenizationCache(), sourceFactory, null, cancellationToken);

            return composer.ComposeFragment
            (
                ResolveSource(filePath),
                null,
                null
            );
        }

        /// <summary>
        /// Composes a registered source while caching its referenced sources for the supplied snapshot.
        /// </summary>
        public static ComposedTemplate Compose
        (
            SourceDocument document,
            TemplateTokenizationCache tokenizationCache,
            Func<SourceDocument, TextReader> sourceFactory,
            Action<SourceDocument> sourceObserved,
            CancellationToken cancellationToken
        )
        {
            TemplateComposer composer = new(tokenizationCache, sourceFactory, sourceObserved, cancellationToken);

            return composer.ComposeFragment
            (
                new TemplateSource(document),
                null,
                null
            );
        }

        /// <summary>
        /// Composes caller-owned template text and closes all included and extended sources before returning.
        /// </summary>
        public static ComposedTemplate Compose
        (
            TextReader sourceReader,
            Func<SourceDocument, TextReader> sourceFactory,
            SourceDocument? document = null,
            CancellationToken cancellationToken = default
        ) =>
            Compose(sourceReader, new TemplateTokenizationCache(), sourceFactory, document, cancellationToken);

        /// <summary>
        /// Composes caller-owned template text while caching its referenced sources.
        /// </summary>
        public static ComposedTemplate Compose
        (
            TextReader sourceReader,
            TemplateTokenizationCache tokenizationCache,
            Func<SourceDocument, TextReader> sourceFactory,
            SourceDocument? document,
            CancellationToken cancellationToken
        )
        {
            TemplateComposer composer = new(tokenizationCache, sourceFactory, null, cancellationToken);

            return composer.ComposeFragment
            (
                new TemplateSource(document),
                sourceReader,
                null
            );
        }
    }
}
