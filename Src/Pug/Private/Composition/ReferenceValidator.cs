/********************************************************************************
* ReferenceValidator.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Text;

namespace Pug.Composition
{
    using Lexer;
    using Properties;

    /// <summary>
    /// Validates template references and cached fragments against the active composition chain.
    /// </summary>
    /// <param name="diagnostics">The shared pipeline bag receiving reference errors.</param>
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
        /// Records a physical dependency and adds it to the active reference chain after checking for cycles.
        /// </summary>
        /// <remarks>Sources without physical paths are accepted without dependency or cycle tracking.</remarks>
        /// <returns>Whether composition may proceed. A cycle is reported to the diagnostic bag without changing the chain.</returns>
        public bool TryAddReference(TemplateReference source, ValueToken<string>? reference, ISet<TemplateReference> dependencies)
        {
            if (source.Identity.FilePath is null)
                return true;

            dependencies.Add(source);

            if (_references.Contains(source.Identity))
            {
                const string c_arrow = " -> ";

                StringBuilder referenceChain = new();

                // IndexOf scans linearly; this cost is confined to cycle diagnostics.
                for (int index = _references.IndexOf(_references[source.Identity]); index < _references.Count; index++)
                    AppendChain(_references[index]);

                AppendChain(source);

                diagnostics.AddCompositionError
                (
                    DiagnosticCode.CircularTemplateReference,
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
        /// <para>
        /// Only completed fragments are cached, but inheritance can make a fragment succeed in one
        /// context and close a cycle in another. Block overrides determine which includes survive,
        /// so successful composition does not guarantee safe reuse under every active reference chain.
        /// </para>
        /// <para>
        /// Rejects reuse when a non-literal dependency is already in the active reference chain.
        /// Composition then traverses the fragment again so <see cref="TryAddReference"/> can report
        /// the cycle at the offending directive.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// // A.pug
        /// block content
        ///   p Default
        ///
        /// // B.pug
        /// extends A.pug
        /// block content
        ///   include D.pug
        ///
        /// // D.pug
        /// extends B.pug
        /// block content
        ///   p Safe
        /// </code>
        /// <para>
        /// Including D first succeeds because its block override replaces B's include of D.
        /// The cached fragment retains D, B, and A as dependencies. Including B afterward keeps
        /// B's include of D, but B is already active when that include is reached. Reusing cached D
        /// would hide the cycle caused by D extending B. Rejecting reuse lets composition report it.
        /// </para>
        /// </example>
        public bool CanReuseFragment(ComposedTemplate fragment)
        {
            foreach (TemplateReference dependency in fragment.Dependencies)
                // Literal sources are dependencies for invalidation, but cannot introduce a cycle.
                if (!dependency.IsLiteral && _references.Contains(dependency.Identity))
                    return false;

            return true;
        }
    }
}
