/********************************************************************************
* TemplateTokenReader.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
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
    /// Enumerates a composed token stream while resolving inheritance eagerly and included templates lazily.
    /// </summary>
    internal sealed partial class TemplateTokenReader : IEnumerator<Token>
    {
        #region Private
        /// <summary>
        /// Retains source metadata used to describe a circular template reference.
        /// </summary>
        private sealed record SourceReference(TemplateSourceIdentity Identity, SourceDocument? Document);

        private static readonly Func<SourceDocument, TextReader> s_fileSourceFactory = static document => File.OpenText(document.FilePath!);

        private readonly KeyedList<TemplateSourceIdentity, SourceReference> _references = new(static reference => reference.Identity);
        private readonly List<SourceFrame> _sources = [];
        private readonly KeyedList<string, NameSyntax> _usings = new(static @using => @using.ToFullString(), StringComparer.Ordinal);
        private readonly Func<SourceDocument, TextReader> _sourceFactory;

        private int _indentationWidth;
        private bool _disposed;

        private TemplateTokenReader(ResolvedTemplateSource source, Func<SourceDocument, TextReader> sourceFactory)
        {
            _sourceFactory = sourceFactory;

            using (source)
                PushSource(source, indentationOffset: 0, isEntry: true, reference: null);
        }

        private void AddUsing(UsingToken token)
        {
            NameSyntax @using = token.Value
                .WithoutTrivia()
                .NormalizeWhitespace();

            string fullName = @using.ToFullString();

            if (!_usings.Contains(fullName))
                _usings.Add(@using);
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

        private void RemoveSourceReferences(int firstReferenceIndex)
        {
            while (_references.Count > firstReferenceIndex)
                _references.RemoveAt(_references.Count - 1);
        }

        private static ResolvedTemplateSource ResolveSource(string reference, SourceDocument? referringDocument, Func<SourceDocument, TextReader> sourceFactory, bool isEntry)
        {
            string filePath = Path.IsPathRooted(reference) || isEntry
                ? reference
                : Path.Combine
                (
                    Path.GetDirectoryName
                    (
                        Path.GetFullPath(referringDocument?.FilePath ?? throw new InvalidOperationException(Resources.TemplateTokenReader_MissingReferringPath))
                    ),
                    reference
                );

            TemplateSourceIdentity identity = new(filePath);
            SourceDocument document = new(Path.GetFileName(identity.FilePath), identity.FilePath);

            return new ResolvedTemplateSource
            (
                identity,
                new SourceReader(sourceFactory(document), document)
            );
        }

        private ResolvedTemplateSource ResolveReferencedSource(KeywordValueToken reference, string resolutionFailureMessage)
        {
            try
            {
                return ResolveSource(reference.Value, reference.Document, _sourceFactory, isEntry: false);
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
        #endregion

        /// <summary>
        /// Creates a reader for a physical entry template.
        /// </summary>
        /// <param name="filePath">The entry template file path.</param>
        public TemplateTokenReader(string filePath) : this(filePath, s_fileSourceFactory) { }

        /// <summary>
        /// Creates a reader for a physical entry template using the supplied source factory.
        /// </summary>
        /// <param name="filePath">The entry template file path.</param>
        /// <param name="sourceFactory">The factory used to open the entry, included, and extended sources.</param>
        public TemplateTokenReader(string filePath, Func<SourceDocument, TextReader> sourceFactory) : this(ResolveSource(filePath, referringDocument: null, sourceFactory, isEntry: true), sourceFactory) { }

        /// <summary>
        /// Creates a reader for caller-owned template text.
        /// </summary>
        /// <param name="source">The entry template text. The reader remains open after this instance is disposed.</param>
        /// <param name="document">The entry source document, if known.</param>
        public TemplateTokenReader(TextReader source, SourceDocument? document = null) : this(source, document, s_fileSourceFactory) { }

        /// <summary>
        /// Creates a reader for caller-owned template text using the supplied source factory for included and extended sources.
        /// </summary>
        /// <param name="source">The entry template text. The reader remains open after this instance is disposed.</param>
        /// <param name="document">The entry source document, if known.</param>
        /// <param name="sourceFactory">The factory used to open included and extended sources.</param>
        public TemplateTokenReader(TextReader source, SourceDocument? document, Func<SourceDocument, TextReader> sourceFactory)
        {
            _sourceFactory = sourceFactory;

            using ResolvedTemplateSource resolvedSource = new
            (
                new TemplateSourceIdentity(document),
                new SourceReader(source, document, leaveOpen: true)
            );

            PushSource
            (
                resolvedSource,
                indentationOffset: 0,
                isEntry: true,
                reference: null
            );
        }

        /// <summary>
        /// Gets the current composed token, or null when the reader is not positioned on a token.
        /// </summary>
        public Token Current { get; private set; } = null!;

        /// <summary>
        /// Gets a value indicating whether the entry end-of-source token has been read.
        /// </summary>
        public bool IsComplete { get; private set; }

        /// <summary>
        /// Gets the distinct using namespaces discovered so far in first-discovery order.
        /// </summary>
        public IReadOnlyList<NameSyntax> Usings => _usings;

        /// <summary>
        /// Advances to the next composed token.
        /// </summary>
        /// <returns><see langword="true" /> when the enumerator advanced; otherwise, <see langword="false" />.</returns>
        public bool MoveNext()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(TemplateTokenReader));

            Current = null!;

            while (_sources.Count > 0)
            {
                SourceFrame source = _sources[^1];

                if (!source.MoveNext())
                {
                    PopSource();
                    continue;
                }

                Current = source.Current;

                switch (Current)
                {
                    case UsingToken usingToken:
                        AddUsing(usingToken);
                        continue;

                    case IncludeToken includeToken:
                        PushIncludedSource(includeToken);
                        continue;

                    case IndentationToken indentation:
                        _indentationWidth = indentation.Width;
                        return true;

                    case EosToken:
                        bool isEntry = source.IsEntry;
                        PopSource();

                        if (isEntry)
                        {
                            IsComplete = true;
                            return true;
                        }

                        continue;

                    default:
                        return true;
                }
            }

            Current = null!;
            IsComplete = true;
            return false;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
                return;

            _sources.Clear();
            _references.Clear();

            Current = null!;
            _disposed = true;
        }

        object IEnumerator.Current => Current;

        void IEnumerator.Reset() => throw new NotImplementedException();
    }
}
