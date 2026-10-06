/********************************************************************************
* TemplateComposer.References.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Pug.Composition
{
    using Exceptions;
    using Lexer;
    using Properties;

    internal sealed partial class TemplateComposer
    {
        private readonly KeyedList<SourcePathIdentity, TemplateReference> _references = new(static source => source.Identity);

        /// <summary>
        /// Records a dependency and adds it to the active reference chain after checking for cycles.
        /// </summary>
        private void AddReference(TemplateReference source, KeywordValueToken? reference, ISet<TemplateReference> dependencies)
        {
            if (source.Identity.FilePath is not null)
                dependencies.Add(source);

            if (_references.Contains(source.Identity))
            {
                const string c_arrow = " -> ";

                StringBuilder referenceChain = new();

                for (int index = _references.IndexOfKey(source.Identity); index < _references.Count; index++)
                {
                    if (referenceChain.Length > 0)
                        referenceChain.Append(c_arrow);

                    TemplateReference referencedSource = _references[index];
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
        /// Prevents cached fragments from bypassing circular dependency detection.
        /// </summary>
        /// <remarks>
        /// Rejects reuse when a non-literal dependency is already in the active reference chain.
        /// Composition then traverses the fragment again so <see cref="AddReference"/> can report
        /// the cycle at the offending directive.
        /// </remarks>
        private bool CanReuseFragment(CompositionResult fragment) => !fragment.Dependencies.Any
        (
            // Literal sources are dependencies for invalidation, but cannot introduce a cycle.
            dep => !dep.IsLiteral && _references.Contains(dep.Identity)
        );

        /// <summary>
        /// Restores the caller's active reference chain after a fragment returns or throws.
        /// </summary>
        private void RestoreReferences(int checkpoint)
        {
            // A fragment can add several inheritance ancestors before expanding its includes.
            while (_references.Count > checkpoint)
                _references.RemoveAt(_references.Count - 1);
        }
    }
}
