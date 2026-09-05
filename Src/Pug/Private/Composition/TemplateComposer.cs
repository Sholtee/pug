/********************************************************************************
* TemplateComposer.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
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

        private static readonly Func<SourceDocument, TextReader> s_fileSourceFactory = static document => File.OpenText(document.FilePath!);

        private readonly KeyedList<TemplateSourceIdentity, SourceReference> _references = new(static reference => reference.Identity);

        private readonly Func<SourceDocument, TextReader> _sourceFactory;

        private readonly KeyedList<string, NameSyntax> _usings = new(static @using => @using.ToFullString(), StringComparer.Ordinal);

        private readonly List<Token> _tokens = [];

        private int _indentationWidth;

        private TemplateComposer(Func<SourceDocument, TextReader>? sourceFactory) => _sourceFactory = sourceFactory ?? s_fileSourceFactory;

        private void AddUsing(UsingToken token)
        {
            NameSyntax @using = token
                .Value
                .WithoutTrivia()
                .NormalizeWhitespace();

            if (!_usings.Contains(@using.ToFullString()))
                _usings.Add(@using);
        }

        private void AddSourceReference(ResolvedTemplateSource source, KeywordValueToken? reference)
        {
            if (_references.Contains(source.Identity))
                throw CreateCircularReferenceException(reference!, source);

            _references.Add(new SourceReference(source.Identity, source.Reader.Document));
        }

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
                reference.Start,
                reference.Document
            );
        }

        /// <summary>
        /// Reads inheritance layers and returns the composed root layout.
        /// </summary>
        private ReadOnlyMemory<Token> ReadInheritance(ReadOnlyMemory<Token> body, ExtendsToken extends)
        {
            InheritanceComposer composer = new(_indentationWidth);
            composer.AddLayer(body);

            while (true)
            {
                using ResolvedTemplateSource parent = ResolveReferencedSource
                (
                    extends,
                    Resources.TemplateTokenReader_ExtendsSourceResolutionFailed
                );

                AddSourceReference(parent, extends);

                body = ReadSource(parent, out ExtendsToken? parentExtends);

                if (parentExtends is null)
                    return composer.Compose(body);

                composer.AddLayer(body);
                extends = parentExtends;
            }
        }

        private void AppendTokens(ReadOnlyMemory<Token> tokens, bool isEntry)
        {
            foreach (Token token in tokens.Span)
            {
                switch (token)
                {
                    case BlockToken block:
                        throw new SourceException(Resources.TemplateTokenReader_UnexpectedBlock, block.Start, block.Document);

                    case ExtendsToken extends:
                        throw new SourceException(Resources.TemplateTokenReader_InvalidExtends, extends.Start, extends.Document);

                    case IncludeToken include:
                    {
                        using ResolvedTemplateSource source = ResolveReferencedSource
                        (
                            include,
                            Resources.TemplateTokenReader_IncludeSourceResolutionFailed
                        );

                        ReadTemplate(source, isEntry: false, include);
                        continue;
                    }

                    case IndentationToken indentation:
                        _indentationWidth = indentation.Width;
                        break;

                    case EosToken when !isEntry:
                        continue;
                }

                _tokens.Add(token);
            }
        }

        /// <summary>
        /// Appends the effective layout, expanding includes at their current indentation.
        /// </summary>
        private void ReadTemplate(ResolvedTemplateSource source, bool isEntry, KeywordValueToken? reference)
        {
            int firstReferenceIndex = _references.Count;

            try
            {
                AddSourceReference(source, reference);

                ReadOnlyMemory<Token> body = ReadSource(source, out ExtendsToken? extends);

                if (extends is not null)
                    body = ReadInheritance(body, extends);

                AppendTokens(body, isEntry);
            }
            finally
            {
                while (_references.Count > firstReferenceIndex)
                    _references.RemoveAt(_references.Count - 1);
            }
        }

        private ResolvedTemplateSource ResolveSource(string filePath)
        {
            filePath = Path.GetFullPath(filePath);

            SourceDocument document = new(Path.GetFileName(filePath), filePath);

            return new ResolvedTemplateSource(_sourceFactory(document), document);
        }

        /// <summary>
        /// Reads the header and returns the body offset, preserving leading trivia when no header is present.
        /// </summary>
        private int ReadPreamble(ReadOnlySpan<Token> tokens, out ExtendsToken? extends)
        {
            int index = 0;
            bool hasHeader = false;

            while (true)
            {
                if (tokens[index] is NewlineToken or SilentCommentToken)
                    index++;
                else if (tokens[index] is UsingToken @using)
                {
                    AddUsing(@using);
                    hasHeader = true;
                    index++;
                }
                else
                    break;
            }

            extends = tokens[index] as ExtendsToken;

            if (extends is not null)
            {
                hasHeader = true;

                do
                    index++;
                while (tokens[index] is NewlineToken or SilentCommentToken);
            }

            return hasHeader ? index : 0;
        }

        private ReadOnlyMemory<Token> ReadSource(ResolvedTemplateSource source, out ExtendsToken? extends)
        {
            ReadOnlyMemory<Token> tokens = new([.. Lexer.Tokenize(source.Reader, _indentationWidth)]);
            return tokens[ReadPreamble(tokens.Span, out extends)..];
        }

        private ResolvedTemplateSource ResolveReferencedSource(KeywordValueToken reference, string resolutionFailureMessage)
        {
            try
            {
                string filePath = reference.Value;

                if (!Path.IsPathRooted(filePath))
                {
                    string referringFilePath = reference.Document?.FilePath ?? throw new InvalidOperationException(Resources.TemplateTokenReader_MissingReferringPath);
                    filePath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(referringFilePath)), filePath);
                }

                return ResolveSource(filePath);
            }
            catch (Exception exception)
            {
                throw new SourceException
                (
                    string.Format
                    (
                        Resources.Culture,
                        resolutionFailureMessage,
                        reference.Value
                    ),
                    reference.Start,
                    reference.Document,
                    exception
                );
            }
        }

        private ComposedTemplate Compose(ResolvedTemplateSource source)
        {
            using (source)
                ReadTemplate(source, isEntry: true, reference: null);

            return new ComposedTemplate(_tokens, _usings);
        }
        #endregion

        /// <summary>
        /// Composes a physical entry template and closes all sources opened by the factory before returning.
        /// </summary>
        /// <param name="filePath">The entry template file path.</param>
        /// <param name="sourceFactory">The factory used to open the entry, included, and extended sources.</param>
        public static ComposedTemplate Compose(string filePath, Func<SourceDocument, TextReader>? sourceFactory = null)
        {
            TemplateComposer composer = new(sourceFactory);
            return composer.Compose(composer.ResolveSource(filePath));
        }

        /// <summary>
        /// Composes caller-owned template text and closes all included and extended sources before returning.
        /// </summary>
        /// <param name="source">The entry template text. This reader remains open.</param>
        /// <param name="document">The entry source document, if known.</param>
        /// <param name="sourceFactory">The factory used to open included and extended sources.</param>
        public static ComposedTemplate Compose(TextReader source, SourceDocument? document = null, Func<SourceDocument, TextReader>? sourceFactory = null)
        {
            TemplateComposer composer = new(sourceFactory);
            return composer.Compose(new ResolvedTemplateSource(source, document, leaveOpen: true));
        }
    }
}
