/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis;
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
    internal sealed class TemplateComposer
    {
        #region Private
        /// <summary>
        /// Retains source metadata used to describe a circular template reference.
        /// </summary>
        private sealed record SourceReference(TemplateSourceIdentity Identity, SourceDocument? Document);

        /// <summary>
        /// Identifies one resolved template source during composition.
        /// </summary>
        /// <remarks>
        /// File-backed identities compare the absolute paths produced by <see cref="Path.GetFullPath(string)"/>.
        /// The comparison is case-insensitive on Windows and case-sensitive on other platforms. File-system
        /// aliases such as symbolic links, junctions, bind mounts, and hard links are not resolved.
        /// </remarks>
        /// <param name="filePath">The source file path. A <see langword="null"/> or empty value creates an anonymous identity.</param>
        private sealed class TemplateSourceIdentity(string? filePath) : IEquatable<TemplateSourceIdentity>
        {
            private static readonly StringComparer s_filePathComparer = Path.DirectorySeparatorChar is '\\'
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal;

            public TemplateSourceIdentity(SourceDocument? document) : this(document?.FilePath)
            {
            }

            public string? FilePath { get; } = filePath is { Length: > 0 }
                ? Path.GetFullPath(filePath)
                : null;

            public bool Equals(TemplateSourceIdentity? other) => ReferenceEquals(this, other) ||
            (
                FilePath is { } filePath &&
                other?.FilePath is { } otherFilePath &&
                s_filePathComparer.Equals(filePath, otherFilePath)
            );

            public override bool Equals(object? obj) => Equals(obj as TemplateSourceIdentity);

            public override int GetHashCode() => FilePath is { } filePath
                ? s_filePathComparer.GetHashCode(filePath)
                : RuntimeHelpers.GetHashCode(this);
        }

        /// <summary>
        /// Owns a resolved template or raw include source and its canonical identity.
        /// </summary>
        private sealed class ResolvedTemplateSource(TextReader source, SourceDocument? document, bool leaveOpen = false) : IDisposable
        {
            public TemplateSourceIdentity Identity { get; } = new(document);

            public SourceReader Reader { get; } = new(source, document, leaveOpen: leaveOpen);

            public void Dispose() => Reader.Dispose();
        }

        private readonly CancellationToken _cancellationToken;

        private readonly KeyedList<TemplateSourceIdentity, SourceReference> _references = new(static reference => reference.Identity);

        private readonly Func<SourceDocument, TextReader> _sourceFactory;

        private readonly KeyedList<string, NameSyntax> _usings = new(static @using => @using.ToFullString(), StringComparer.Ordinal);

        private readonly List<Token> _tokens = [];

        private TemplateComposer(Func<SourceDocument, TextReader> sourceFactory, CancellationToken cancellationToken)
        {
            _cancellationToken = cancellationToken;
            _sourceFactory = sourceFactory;
        }

        /// <summary>
        /// Adds a source to the active reference chain, rejecting circular references.
        /// </summary>
        private void AddSourceReference(ResolvedTemplateSource source, KeywordValueToken? reference)
        {
            if (_references.Contains(source.Identity))
                throw CreateCircularReferenceException(reference!, source);

            _references.Add(new SourceReference(source.Identity, source.Reader.Document));
        }

        /// <summary>
        /// Creates a diagnostic describing the circular reference completed by the given source.
        /// </summary>
        private SourceException CreateCircularReferenceException(KeywordValueToken reference, ResolvedTemplateSource source)
        {
            const string c_arrow = " -> ";

            int firstSourceIndex = _references.IndexOfKey(source.Identity);
            StringBuilder referenceChain = new();

            for (int index = firstSourceIndex; index < _references.Count; index++)
            {
                if (referenceChain.Length > 0)
                    referenceChain.Append(c_arrow);

                SourceReference sourceReference = _references[index];
                referenceChain.Append(sourceReference.Document?.Name ?? sourceReference.Identity.FilePath);
            }

            referenceChain
                .Append(c_arrow)
                .Append(source.Reader.Document?.Name ?? source.Identity.FilePath);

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
        /// Reads and composes every layer in an inheritance chain at the supplied mounting indentation.
        /// </summary>
        private ReadOnlyMemory<Token> ReadInheritance(ReadOnlyMemory<Token> body, ExtendsToken extends, int indentationWidth)
        {
            InheritanceComposer composer = new(indentationWidth);
            composer.AddLayer(body);

            while (true)
            {
                using ResolvedTemplateSource parent = ResolveReferencedSource
                (
                    extends,
                    Resources.TemplateTokenReader_ExtendsSourceResolutionFailed
                );

                AddSourceReference(parent, extends);

                body = ReadSource(parent, indentationWidth, out ExtendsToken? parentExtends);

                if (parentExtends is null)
                    return composer.Compose(body);

                composer.AddLayer(body);
                extends = parentExtends;
            }
        }

        /// <summary>
        /// Appends effective tokens, expanding includes at their current indentation.
        /// </summary>
        private void AppendTokens(ReadOnlyMemory<Token> tokens, int indentationWidth, bool isEntry)
        {
            int currentIndentationWidth = indentationWidth;

            foreach (Token token in tokens.Span)
            {
                _cancellationToken.ThrowIfCancellationRequested();

                switch (token)
                {
                    case BlockToken block:
                        throw new SourceException(Resources.TemplateTokenReader_UnexpectedBlock, block.SourceSpan.Start, block.SourceSpan.Document);

                    case ExtendsToken extends:
                        throw new SourceException(Resources.TemplateTokenReader_InvalidExtends, extends.SourceSpan.Start, extends.SourceSpan.Document);

                    case IncludePathToken includePath:
                    {
                        // Pass the included file to the filter as literal pipeless text without lexing its contents.
                        using ResolvedTemplateSource source = ResolveReferencedSource
                        (
                            includePath,
                            Resources.TemplateTokenReader_IncludeSourceResolutionFailed
                        );

                        string content = source.Reader.ReadUntil(0, []).ToString();

                        _tokens.Add
                        (
                            new StartPipelessTextToken
                            {
                                SourceSpan = includePath.SourceSpan
                            }
                        );

                        // A literal expression preserves file text without re-lexing it and also
                        // retains exact whitespace when the composed tokens are written as Pug.
                        _tokens.Add
                        (
                            new TextInterpolationToken
                            {
                                SourceSpan = new
                                (
                                    source.Reader.Document,
                                    source.Reader.Location,
                                    source.Reader.Consume(content.Length)
                                ),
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
                        continue;
                    }

                    case IncludeToken include:
                    {
                        using ResolvedTemplateSource source = ResolveReferencedSource
                        (
                            include,
                            Resources.TemplateTokenReader_IncludeSourceResolutionFailed
                        );

                        ReadTemplate(source, currentIndentationWidth, isEntry: false, include);
                        continue;
                    }

                    case IndentationToken indentation:
                        currentIndentationWidth = indentation.Width;
                        break;

                    case EosToken when !isEntry:
                        continue;
                }

                _tokens.Add(token);
            }
        }

        /// <summary>
        /// Reads a template at the supplied indentation, composes its inheritance, and appends its effective tokens.
        /// </summary>
        private void ReadTemplate(ResolvedTemplateSource source, int indentationWidth, bool isEntry, KeywordValueToken? reference)
        {
            int firstReferenceIndex = _references.Count;

            try
            {
                AddSourceReference(source, reference);

                ReadOnlyMemory<Token> body = ReadSource(source, indentationWidth, out ExtendsToken? extends);

                if (extends is not null)
                    body = ReadInheritance(body, extends, indentationWidth);

                AppendTokens(body, indentationWidth, isEntry);
            }
            finally
            {
                while (_references.Count > firstReferenceIndex)
                    _references.RemoveAt(_references.Count - 1);
            }
        }

        /// <summary>
        /// Resolves a source path and wraps failures with the available source context.
        /// </summary>
        private ResolvedTemplateSource ResolveSource(string filePath, string resolutionFailureMessage, ValueToken<string>? reference = null)
        {
            SourceDocument? errorDocument = reference?.SourceSpan.Document;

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

                SourceDocument document = new
                (
                    Path.GetFileName(filePath),
                    Path.GetFullPath(filePath)
                );

                if (reference is null)
                    errorDocument = document;

                return new ResolvedTemplateSource(_sourceFactory(document), document);
            }
            catch (Exception exception) when (exception is not (SourceException or OperationCanceledException))
            {
                throw new SourceException
                (
                    string.Format(Resources.Culture, resolutionFailureMessage, reference?.Value ?? Path.GetFileName(filePath)),
                    reference?.SourceSpan.Start ?? new SourceLocation(1, 1),
                    errorDocument,
                    exception
                );
            }
        }

        /// <summary>
        /// Tokenizes a source, collects its preamble, and returns its effective body.
        /// </summary>
        private ReadOnlyMemory<Token> ReadSource(ResolvedTemplateSource source, int indentationWidth, out ExtendsToken? extends)
        {
            ReadOnlyMemory<Token> tokens = new([.. Lexer.Tokenize(source.Reader, indentationWidth, _cancellationToken)]);

            ReadOnlySpan<Token> tokenSpan = tokens.Span;

            int index = 0;

            bool hasHeader = false;

            while (true)
            {
                if (tokenSpan[index] is NewlineToken or SilentCommentToken)
                    index++;
                else if (tokenSpan[index] is UsingToken @using)
                {
                    NameSyntax usingName = @using
                        .Value
                        .WithoutTrivia()
                        .NormalizeWhitespace();

                    if (!_usings.Contains(usingName.ToFullString()))
                        _usings.Add(usingName);

                    hasHeader = true;
                    index++;
                }
                else
                    break;
            }

            if ((extends = tokenSpan[index] as ExtendsToken) is not null)
            {
                hasHeader = true;

                do
                    index++;
                while (tokenSpan[index] is NewlineToken or SilentCommentToken);
            }

            return tokens[(hasHeader ? index : 0)..];
        }

        private ResolvedTemplateSource ResolveReferencedSource(ValueToken<string> reference, string resolutionFailureMessage) =>
            ResolveSource(reference.Value, resolutionFailureMessage, reference);

        private ComposedTemplate Compose(ResolvedTemplateSource source)
        {
            _cancellationToken.ThrowIfCancellationRequested();

            ReadTemplate(source, indentationWidth: 0, isEntry: true, reference: null);

            return new ComposedTemplate(_tokens, _usings);
        }
        #endregion

        /// <summary>
        /// Composes a physical entry template and closes all sources opened by the factory before returning.
        /// </summary>
        /// <param name="filePath">The entry template file path.</param>
        /// <param name="sourceFactory">The factory used to open the entry, included, and extended sources.</param>
        /// <param name="cancellationToken">A token that can cancel composition.</param>
        public static ComposedTemplate Compose(string filePath, Func<SourceDocument, TextReader> sourceFactory, CancellationToken cancellationToken = default)
        {
            TemplateComposer composer = new(sourceFactory, cancellationToken);

            using ResolvedTemplateSource source = composer.ResolveSource(filePath, Resources.TemplateComposer_SourceResolutionFailed);

            return composer.Compose(source);
        }

        /// <summary>
        /// Composes caller-owned template text and closes all included and extended sources before returning.
        /// </summary>
        /// <param name="sourceReader">The entry template text. This reader remains open.</param>
        /// <param name="sourceFactory">The factory used to open included and extended sources.</param>
        /// <param name="document">The entry source document, if known.</param>
        /// <param name="cancellationToken">A token that can cancel composition.</param>
        public static ComposedTemplate Compose(TextReader sourceReader, Func<SourceDocument, TextReader> sourceFactory, SourceDocument? document = null, CancellationToken cancellationToken = default)
        {
            TemplateComposer composer = new(sourceFactory, cancellationToken);

            using ResolvedTemplateSource source = new(sourceReader, document, leaveOpen: true);

            return composer.Compose(source);
        }
    }
}
