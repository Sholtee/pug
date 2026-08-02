/********************************************************************************
* TemplateTokenReader.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Enumerates a composed token stream while resolving included templates lazily.
    /// </summary>
    internal sealed class TemplateTokenReader : IEnumerator<Token>
    {
        #region Private
        private sealed class KeyedList<TKey, TItem>(Func<TItem, TKey> getKeyForItem, IEqualityComparer<TKey>? comparer = null): KeyedCollection<TKey, TItem>(comparer, dictionaryCreationThreshold: 0) where TKey : notnull
        {
            protected override TKey GetKeyForItem(TItem item) => getKeyForItem(item);

            public int IndexOfKey(TKey key) => IndexOf(this[key]);
        }

        /// <summary>
        /// Owns the state and resources for one active template source on the composition stack.
        /// </summary>
        /// <param name="source">The resolved source represented by the frame.</param>
        /// <param name="tokens">The source's lazy token enumerator.</param>
        /// <param name="isEntry">Whether the frame represents the entry template.</param>
        private sealed class SourceFrame(ResolvedTemplateSource source, IEnumerator<Token> tokens, bool isEntry) : IDisposable
        {
            public SourceDocument? Document { get; } = source.Reader.Document;

            public TemplateSourceIdentity Identity { get; } = source.Identity;

            public bool IsEntry { get; } = isEntry;

            public IEnumerator<Token> Tokens { get; } = tokens;

            public void Dispose()
            {
                Tokens.Dispose();
                source.Dispose();
            }
        }

        private readonly Stack<int> _indentationWidths = new([0]);
        private readonly KeyedList<TemplateSourceIdentity, SourceFrame> _sources = new(static source => source.Identity);
        private readonly KeyedList<string, NameSyntax> _usings = new(static @using => @using.ToFullString(), StringComparer.Ordinal);
        private readonly ITemplateSourceResolver _sourceResolver;

        private bool _disposed;

        private TemplateTokenReader(ResolvedTemplateSource source, ITemplateSourceResolver sourceResolver)
        {
            _sourceResolver = sourceResolver;
            PushSource(source, indentationOffset: 0, isEntry: true, include: null);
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

        private SourceException CreateCircularReferenceException(IncludeToken include, ResolvedTemplateSource source)
        {
            const string c_arrow = " -> ";

            int firstSourceIndex = _sources.IndexOfKey(source.Identity);
            StringBuilder referenceChain = new();

            for (int index = firstSourceIndex; index < _sources.Count; index++)
            {
                if (referenceChain.Length > 0)
                    referenceChain.Append(c_arrow);

                SourceFrame frame = _sources[index];
                referenceChain.Append(frame.Document?.Name ?? frame.Identity.FilePath);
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
                include.Start,
                include.Document
            );
        }

        private void PopSource()
        {
            using SourceFrame source = _sources[^1];

            _sources.RemoveAt(_sources.Count - 1);
        }

        private void PushIncludedSource(IncludeToken include)
        {
            ResolvedTemplateSource source;

            try
            {
                source = _sourceResolver.Resolve(include.Value, include.Document);
            }
            catch (Exception exception)
            {
                throw new SourceException
                (
                    string.Format
                    (
                        Resources.Culture,
                        Resources.TemplateTokenReader_SourceResolutionFailed,
                        include.Value
                    ),
                    include.Start,
                    include.Document,
                    exception
                );
            }

            PushSource
            (
                source,
                _indentationWidths.Peek(),
                isEntry: false,
                include
            );
        }

        private void PushSource(ResolvedTemplateSource source, int indentationOffset, bool isEntry, IncludeToken? include)
        {
            if (_sources.Contains(source.Identity))
            {
                SourceException exception = CreateCircularReferenceException(include!, source);
                source.Dispose();

                throw exception;
            }

            IEnumerator<Token>? tokens = null;

            try
            {
                tokens = Lexer
                    .Tokenize(source.Reader, indentationOffset)
                    .GetEnumerator();

                _sources.Add
                (
                    new SourceFrame(source, tokens, isEntry)
                );
            }
            catch
            {
                tokens?.Dispose();
                source.Dispose();

                throw;
            }
        }
        #endregion

        /// <summary>
        /// Creates a reader for a physical entry template.
        /// </summary>
        /// <param name="filePath">The entry template file path.</param>
        public TemplateTokenReader(string filePath) : this(filePath, FileTemplateSourceResolver.Instance) { }

        /// <summary>
        /// Creates a reader for an entry template resolved by the supplied resolver.
        /// </summary>
        /// <param name="reference">The entry template reference.</param>
        /// <param name="sourceResolver">The resolver used for the entry and included sources.</param>
        public TemplateTokenReader(string reference, ITemplateSourceResolver sourceResolver) : this(sourceResolver.Resolve(reference), sourceResolver) { }

        /// <summary>
        /// Creates a reader for caller-owned template text.
        /// </summary>
        /// <param name="source">The entry template text. The reader remains open after this instance is disposed.</param>
        /// <param name="document">The entry source document, if known.</param>
        public TemplateTokenReader(TextReader source, SourceDocument? document = null) : this(source, document, FileTemplateSourceResolver.Instance) { }

        /// <summary>
        /// Creates a reader for caller-owned template text using the supplied resolver for included sources.
        /// </summary>
        /// <param name="source">The entry template text. The reader remains open after this instance is disposed.</param>
        /// <param name="document">The entry source document, if known.</param>
        /// <param name="sourceResolver">The resolver used for included sources.</param>
        public TemplateTokenReader(TextReader source, SourceDocument? document, ITemplateSourceResolver sourceResolver)
        {
            _sourceResolver = sourceResolver;

            PushSource
            (
                new ResolvedTemplateSource
                (
                    TemplateSourceIdentity.FromDocument(document),
                    new SourceReader(source, document, leaveOpen: true)
                ),
                indentationOffset: 0,
                isEntry: true,
                include: null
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

                if (!source.Tokens.MoveNext())
                {
                    PopSource();
                    continue;
                }

                Current = source.Tokens.Current;

                switch (Current)
                {
                    case UsingToken usingToken:
                        AddUsing(usingToken);
                        continue;

                    case IncludeToken includeToken:
                        PushIncludedSource(includeToken);
                        continue;

                    case IndentToken indentToken:
                        _indentationWidths.Push(indentToken.Width);
                        return true;

                    case OutdentToken:
                        _indentationWidths.Pop();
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

            while (_sources.Count > 0)
                PopSource();

            Current = null!;
            _disposed = true;
            GC.SuppressFinalize(this);
        }

        object IEnumerator.Current => Current;

        void IEnumerator.Reset() => throw new NotImplementedException();
    }
}
