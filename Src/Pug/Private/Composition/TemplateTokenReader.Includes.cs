/********************************************************************************
* TemplateTokenReader.Includes.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    using Properties;

    internal sealed partial class TemplateTokenReader
    {
        #region Private
        /// <summary>
        /// Owns the state and resources for one active template source on the composition stack.
        /// </summary>
        private sealed class SourceFrame(ResolvedTemplateSource source, IEnumerator<Token> tokens, bool isEntry, int referenceCount) : IDisposable
        {
            public bool IsEntry { get; } = isEntry;

            public int ReferenceCount { get; } = referenceCount;

            public IEnumerator<Token> Tokens { get; } = tokens;

            public void Dispose()
            {
                Tokens.Dispose();
                source.Dispose();
            }
        }

        private void PopSource()
        {
            using SourceFrame source = _sources[^1];

            _sources.RemoveAt(_sources.Count - 1);
            RemoveSourceReferences(_references.Count - source.ReferenceCount);
        }

        private void PushIncludedSource(IncludeToken include)
        {
            ResolvedTemplateSource source = ResolveReferencedSource
            (
                include,
                Resources.TemplateTokenReader_IncludeSourceResolutionFailed
            );

            PushSource(source, _indentationWidth, isEntry: false, include);
        }

        private void PushSource(ResolvedTemplateSource source, int indentationOffset, bool isEntry, KeywordValueToken? reference)
        {
            int firstReferenceIndex = _references.Count;
            IEnumerator<Token>? tokens = null;

            try
            {
                if (_references.Contains(source.Identity))
                    throw CreateCircularReferenceException(reference!, source);

                _references.Add(new SourceReference(source.Identity, source.Reader.Document));

                tokens = ComposeExtends(source, indentationOffset).GetEnumerator();

                _sources.Add
                (
                    new SourceFrame
                    (
                        source,
                        tokens,
                        isEntry,
                        _references.Count - firstReferenceIndex
                    )
                );
            }
            catch
            {
                tokens?.Dispose();
                source.Dispose();
                RemoveSourceReferences(firstReferenceIndex);

                throw;
            }
        }
        #endregion
    }
}
