/********************************************************************************
* CompositionTraversal.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Text;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;
    using Properties;

    /// <summary>
    /// Tracks active template references and reports observed sources.
    /// </summary>
    internal sealed class CompositionTraversal(Action<SourceDocument>? sourceObserved)
    {
        #region Private
        private readonly KeyedList<TemplateSourceIdentity, TemplateSource> _references = new(static source => source.Identity);

        private void AddReference(TemplateSource source, KeywordValueToken? reference)
        {
            // Observe before validation/opening so failures retain dependency fingerprints.
            sourceObserved?.Invoke(source.Document!);

            if (_references.Contains(source.Identity))
                throw CreateCircularReferenceException(reference!, source);

            _references.Add(source);
        }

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
        #endregion

        /// <summary>
        /// Enters an independently composed fragment.
        /// </summary>
        /// <returns>The active-reference checkpoint to pass to <see cref="EndFragment"/>.</returns>
        /// <remarks>
        /// A fragment can add multiple active references while traversing its inheritance chain. Restoring this checkpoint
        /// removes every reference owned by the fragment while preserving references owned by its caller.
        /// </remarks>
        public int BeginFragment(TemplateSource source, KeywordValueToken? reference)
        {
            int checkpoint = _references.Count;
            AddReference(source, reference);
            return checkpoint;
        }

        /// <summary>
        /// Restores the caller's active reference chain.
        /// </summary>
        public void EndFragment(int checkpoint)
        {
            while (_references.Count > checkpoint)
                _references.RemoveAt(_references.Count - 1);
        }

        /// <summary>
        /// Adds a source that remains active until the enclosing fragment finishes.
        /// </summary>
        public void PushReference(TemplateSource source, KeywordValueToken reference) => AddReference(source, reference);

        /// <summary>
        /// Records a literal source observation without adding it to the active Pug reference chain.
        /// </summary>
        public void ObserveLiteral(TemplateSource source) => sourceObserved?.Invoke(source.Document!);
    }
}
