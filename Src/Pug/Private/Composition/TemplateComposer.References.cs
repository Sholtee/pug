/********************************************************************************
* TemplateComposer.References.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Text;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;
    using Properties;

    internal sealed partial class TemplateComposer
    {
        private readonly KeyedList<TemplateSourceIdentity, TemplateSource> _references = new(static source => source.Identity);

        /// <summary>
        /// Observes a source and adds it to the active reference chain after checking for cycles.
        /// </summary>
        private void AddReference(TemplateSource source, KeywordValueToken? reference)
        {
            // Observe before validation/opening so failures retain dependency fingerprints. Observation
            // belongs to traversal rather than loading, since cached tokenization also represents a dependency.
            sourceObserved?.Invoke(source.Document!);

            if (_references.Contains(source.Identity))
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

                throw new SourceException
                (
                    string.Format
                    (
                        Resources.Culture,
                        Resources.TemplateTokenReader_CircularReference,
                        referenceChain
                    ),
                    reference!.SourceSpan.Start,
                    reference.SourceSpan.Document
                );
            }

            _references.Add(source);
        }

        /// <summary>
        /// Captures the caller's active references for later fragment-cache reuse checks.
        /// </summary>
        private IReadOnlyList<TemplateSourceIdentity> CaptureReferenceContext(int checkpoint)
        {
            TemplateSourceIdentity[] referenceContext = new TemplateSourceIdentity[checkpoint];

            for (int index = 0; index < checkpoint; index++)
                referenceContext[index] = _references[index].Identity;

            return referenceContext;
        }

        /// <summary>
        /// Determines whether the current active chain matches the context in which a fragment succeeded.
        /// </summary>
        private bool MatchesReferenceContext(IReadOnlyList<TemplateSourceIdentity> referenceContext)
        {
            if (referenceContext.Count != _references.Count)
                return false;

            for (int index = 0; index < _references.Count; index++)
            {
                TemplateSourceIdentity
                    cachedIdentity = referenceContext[index],
                    activeIdentity = _references[index].Identity;

                // A reader-only entry has no path and never compares equal as a cycle identity. For
                // cache-context comparison, two pathless slots represent the same entry in this session.
                if (cachedIdentity.FilePath is null ? activeIdentity.FilePath is not null : !cachedIdentity.Equals(activeIdentity))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Restores the caller's active reference chain after a fragment returns or throws.
        /// </summary>
        private void RestoreReferences(int checkpoint)
        {
            // A fragment can add several inheritance ancestors before expanding its includes. Remove
            // every reference added by that branch, leaving the caller's context for the next sibling.
            while (_references.Count > checkpoint)
                _references.RemoveAt(_references.Count - 1);
        }
    }
}
