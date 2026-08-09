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
        /// <summary>
        /// Owns the state and resources for one active template source on the composition stack.
        /// </summary>
        /// <param name="source">The resolved source owned by this frame.</param>
        /// <param name="tokens">The enumerator over the source's inheritance-composed token stream.</param>
        /// <param name="isEntry">Whether this frame represents the entry template.</param>
        /// <param name="referenceCount">The number of active source references owned by this frame.</param>
        /// <remarks>
        /// <para>
        /// <see cref="TemplateTokenReader" /> stores frames as a stack in <c>_sources</c>. The last frame is the
        /// source currently consumed by <see cref="MoveNext" />; an include temporarily pushes another frame above it.
        /// </para>
        /// <code>
        /// TemplateTokenReader
        /// |-- _sources : List&lt;SourceFrame&gt;                 active source stack
        /// |   |-- SourceFrame entry                        bottom / resumed last
        /// |   |   |-- source : ResolvedTemplateSource     owned source and reader
        /// |   |   `-- Tokens : IEnumerator&lt;Token&gt;          ComposeExtends output
        /// |   `-- SourceFrame included                     top / consumed now
        /// |       |-- source : ResolvedTemplateSource
        /// |       `-- Tokens : IEnumerator&lt;Token&gt;
        /// `-- _references : active resolution path         frames plus their extends parents
        /// </code>
        /// <para>
        /// Each frame records how many entries it added to <c>_references</c>. Popping the frame removes that suffix,
        /// disposes its token enumerator and source, and resumes the frame below it. Included end-of-source tokens are
        /// consumed by <see cref="MoveNext" />; only the entry frame's end-of-source token is returned.
        /// </para>
        /// </remarks>
        private sealed class SourceFrame(ResolvedTemplateSource source, IEnumerator<Token> tokens, bool isEntry, int referenceCount) : IDisposable
        {
            /// <summary>
            /// Gets a value indicating whether this frame represents the entry template.
            /// </summary>
            public bool IsEntry { get; } = isEntry;

            /// <summary>
            /// Gets the number of requested-source and inheritance-parent references owned by this frame.
            /// </summary>
            public int ReferenceCount { get; } = referenceCount;

            /// <summary>
            /// Gets the enumerator over the effective token stream produced by inheritance composition.
            /// </summary>
            public IEnumerator<Token> Tokens { get; } = tokens;

            /// <inheritdoc />
            public void Dispose()
            {
                Tokens.Dispose();
                source.Dispose();
            }
        }

        /// <summary>
        /// Pops and disposes the active source frame and removes its entries from the active resolution path.
        /// </summary>
        private void PopSource()
        {
            using SourceFrame source = _sources[^1];

            _sources.RemoveAt(_sources.Count - 1);
            RemoveSourceReferences(_references.Count - source.ReferenceCount);
        }

        /// <summary>
        /// Resolves an include at the current absolute indentation and pushes it as the active source frame.
        /// </summary>
        /// <param name="include">The include directive identifying the source to push.</param>
        /// <exception cref="SourceException">
        /// The included source cannot be resolved, creates a circular reference, or has invalid inheritance content.
        /// </exception>
        private void PushIncludedSource(IncludeToken include)
        {
            ResolvedTemplateSource source = ResolveReferencedSource
            (
                include,
                Resources.TemplateTokenReader_IncludeSourceResolutionFailed
            );

            PushSource(source, _indentationWidth, isEntry: false, include);
        }

        /// <summary>
        /// Composes a resolved source's inheritance chain and pushes its effective token stream onto the source stack.
        /// </summary>
        /// <param name="source">The resolved source whose ownership is transferred to this method.</param>
        /// <param name="indentationOffset">The absolute indentation at which to mount the source.</param>
        /// <param name="isEntry">Whether the source is the entry template.</param>
        /// <param name="reference">The directive that requested the source, or <see langword="null" /> for the entry.</param>
        /// <exception cref="SourceException">
        /// The source creates a circular reference or its inheritance chain cannot be composed.
        /// </exception>
        /// <remarks>
        /// On success, the new <see cref="SourceFrame" /> owns <paramref name="source" /> and the enumerator returned by
        /// <see cref="ComposeExtends" />. On failure, this method disposes both and rolls <c>_references</c> back to its
        /// original length.
        /// </remarks>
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
    }
}
