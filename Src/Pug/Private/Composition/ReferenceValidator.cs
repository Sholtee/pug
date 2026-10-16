/********************************************************************************
* ReferenceValidator.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Validates template references and cached fragments against the active composition chain.
    /// </summary>
    /// <param name="diagnostics">The shared pipeline bag receiving reference errors.</param>
    /// <remarks>
    /// Each composition owns one validator. Includes and inheritance share its active chain;
    /// callers track literal sources separately without adding them to the active chain.
    /// </remarks>
    internal sealed class ReferenceValidator(DiagnosticBag diagnostics)
    {
        private readonly KeyedList<SourcePathIdentity, TemplateReference> _references = new(static source => source.Identity);

        /// <summary>
        /// Restores the caller's active reference chain after a fragment returns or throws.
        /// </summary>
        private void RestoreReferences(int checkpoint)
        {
            // A fragment can add several inheritance ancestors before expanding its includes.
            while (_references.Count > checkpoint)
                _references.RemoveAt(_references.Count - 1);
        }

        /// <summary>
        /// Restores the enclosing reference chain when disposed.
        /// </summary>
        /// <remarks>Scopes must be disposed once, in reverse creation order.</remarks>
        public readonly struct Scope(ReferenceValidator validator, int checkpoint) : IDisposable
        {
            public void Dispose() => validator.RestoreReferences(checkpoint);
        }

        /// <summary>
        /// Begins a scope that keeps new references active until disposal.
        /// </summary>
        public Scope BeginScope() => new(this, _references.Count);

        /// <summary>
        /// Records a dependency and adds it to the active reference chain after checking for cycles.
        /// </summary>
        /// <param name="source">The resolved PUG source to enter.</param>
        /// <param name="reference">The referring directive, or <see langword="null"/> for the entry source.</param>
        /// <param name="dependencies">The current fragment's encountered sources, retained even when a cycle is detected.</param>
        /// <returns>Whether the source was added. A cycle is reported to the diagnostic bag without changing the chain.</returns>
        public bool TryAddReference(TemplateReference source, KeywordValueToken? reference, ISet<TemplateReference> dependencies)
        {
            if (source.Identity.FilePath is not null)
                dependencies.Add(source);

            if (_references.Contains(source.Identity))
            {
                const string c_arrow = " -> ";

                StringBuilder referenceChain = new();

                for (int index = _references.IndexOfKey(source.Identity); index < _references.Count; index++)
                    AppendChain(_references[index]);

                AppendChain(source);

                diagnostics.AddCompositionError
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

                return false;

                void AppendChain(TemplateReference template)
                {
                    if (referenceChain.Length > 0)
                        referenceChain.Append(c_arrow);

                    referenceChain.Append(template.Document?.Name ?? template.Identity.FilePath);
                }
            }

            _references.Add(source);
            return true;
        }

        /// <summary>
        /// Prevents cached fragments from bypassing circular dependency detection.
        /// </summary>
        /// <remarks>
        /// Rejects reuse when a non-literal dependency is already in the active reference chain.
        /// Composition then traverses the fragment again so <see cref="TryAddReference"/> can report
        /// the cycle at the offending directive.
        /// </remarks>
        public bool CanReuseFragment(CompositionResult fragment) => !fragment.Dependencies.Any
        (
            // Literal sources are dependencies for invalidation, but cannot introduce a cycle.
            dep => !dep.IsLiteral && _references.Contains(dep.Identity)
        );
    }
}
