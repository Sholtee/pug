/********************************************************************************
* TemplateImports.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Composition
{
    /// <summary>
    /// Retains distinct normalized namespace imports in first-discovery order.
    /// </summary>
    internal sealed class TemplateImports(ImmutableArray<NameSyntax> names, HashSet<NameSyntax> lookup) : IReadOnlyCollection<NameSyntax>
    {
        private readonly ImmutableArray<NameSyntax> _names = names;

        // Published lookups are privately owned and never mutated. Merges copy only when adding imports.
        private readonly HashSet<NameSyntax> _lookup = lookup;

        /// <summary>
        /// Collects a source preamble without retaining duplicate namespace nodes.
        /// </summary>
        public sealed class Builder
        {
            private readonly ImmutableArray<NameSyntax>.Builder _names = ImmutableArray.CreateBuilder<NameSyntax>();
            private readonly HashSet<NameSyntax> _lookup = new(Empty._lookup.Comparer);

            /// <summary>
            /// Retains the first occurrence of a normalized namespace name.
            /// </summary>
            public void Add(NameSyntax import)
            {
                if (_lookup.Add(import))
                    _names.Add(import);
            }

            /// <summary>
            /// Publishes an immutable import collection.
            /// </summary>
            public TemplateImports Build() => new(_names.ToImmutable(), new HashSet<NameSyntax>(_lookup, _lookup.Comparer));
        }

        /// <summary>
        /// Gets the empty immutable import collection.
        /// </summary>
        public static TemplateImports Empty { get; } = new
        (
            [],
            HashSet<NameSyntax>.Create(static import => import.ToFullString(), StringComparer.Ordinal)
        );

        /// <summary>
        /// Gets the number of distinct imports.
        /// </summary>
        public int Count => _names.Length;

        /// <summary>
        /// Appends imports not already present, comparing normalized namespace text ordinally.
        /// </summary>
        /// <remarks>The original collections remain unchanged; duplicate-only merges reuse this collection.</remarks>
        public TemplateImports Union(IReadOnlyCollection<NameSyntax> imports, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (ReferenceEquals(this, imports) || imports.Count is 0)
                return this;

            if (Count is 0 && imports is TemplateImports existing)
                return existing;

            HashSet<NameSyntax>? lookup = null;
            ImmutableArray<NameSyntax>.Builder? names = null;

            foreach (NameSyntax import in imports)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if ((lookup ?? _lookup).Contains(import))
                    continue;

                lookup ??= new(_lookup, _lookup.Comparer);
                lookup.Add(import);
                names ??= _names.ToBuilder();
                names.Add(import);
            }

            return names is null ? this : new(names.ToImmutable(), lookup!);
        }

        /// <summary>
        /// Enumerates imports in first-discovery order.
        /// </summary>
        public IEnumerator<NameSyntax> GetEnumerator() => ((IEnumerable<NameSyntax>) _names).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
