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
    /// Enumerates a composed token stream while resolving inheritance eagerly and included templates lazily.
    /// </summary>
    internal sealed partial class TemplateTokenReader : IEnumerator<Token>
    {
        #region Private
        /// <summary>
        /// Provides ordered list semantics with dictionary-backed lookup by a key selected from each item.
        /// </summary>
        private sealed class KeyedList<TKey, TItem>(Func<TItem, TKey> getKeyForItem, IEqualityComparer<TKey>? comparer = null) : KeyedCollection<TKey, TItem>(comparer, dictionaryCreationThreshold: 0) where TKey : notnull
        {
            protected override TKey GetKeyForItem(TItem item) => getKeyForItem(item);

            public int IndexOfKey(TKey key) => IndexOf(this[key]);
        }

        /// <summary>
        /// Retains source metadata used to describe a circular template reference.
        /// </summary>
        private sealed record SourceReference(TemplateSourceIdentity Identity, SourceDocument? Document);

        private readonly KeyedList<TemplateSourceIdentity, SourceReference> _references = new(static reference => reference.Identity);
        private readonly List<SourceFrame> _sources = [];
        private readonly KeyedList<string, NameSyntax> _usings = new(static @using => @using.ToFullString(), StringComparer.Ordinal);
        private readonly ITemplateSourceResolver _sourceResolver;

        private int _indentationWidth;
        private bool _disposed;

        private TemplateTokenReader(ResolvedTemplateSource source, ITemplateSourceResolver sourceResolver)
        {
            _sourceResolver = sourceResolver;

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

        private ResolvedTemplateSource ResolveReferencedSource(KeywordValueToken reference, string resolutionFailureMessage)
        {
            try
            {
                return _sourceResolver.Resolve(reference.Value, reference.Document);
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
        public TemplateTokenReader(string filePath) : this(filePath, FileTemplateSourceResolver.Instance) { }

        /// <summary>
        /// Creates a reader for an entry template resolved by the supplied resolver.
        /// </summary>
        /// <param name="reference">The entry template reference.</param>
        /// <param name="sourceResolver">The resolver used for the entry, included, and extended sources.</param>
        public TemplateTokenReader(string reference, ITemplateSourceResolver sourceResolver) : this(sourceResolver.Resolve(reference), sourceResolver) { }

        /// <summary>
        /// Creates a reader for caller-owned template text.
        /// </summary>
        /// <param name="source">The entry template text. The reader remains open after this instance is disposed.</param>
        /// <param name="document">The entry source document, if known.</param>
        public TemplateTokenReader(TextReader source, SourceDocument? document = null) : this(source, document, FileTemplateSourceResolver.Instance) { }

        /// <summary>
        /// Creates a reader for caller-owned template text using the supplied resolver for included and extended sources.
        /// </summary>
        /// <param name="source">The entry template text. The reader remains open after this instance is disposed.</param>
        /// <param name="document">The entry source document, if known.</param>
        /// <param name="sourceResolver">The resolver used for included and extended sources.</param>
        public TemplateTokenReader(TextReader source, SourceDocument? document, ITemplateSourceResolver sourceResolver)
        {
            _sourceResolver = sourceResolver;

            using ResolvedTemplateSource resolvedSource = new
            (
                TemplateSourceIdentity.FromDocument(document),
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
