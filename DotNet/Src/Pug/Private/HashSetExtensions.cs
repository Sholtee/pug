/********************************************************************************
* HashSetExtensions.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Pug
{
    /// <summary>
    /// Provides extensions for building <see cref="HashSet{T}"/> and <see cref="ImmutableHashSet{T}"/> collections.
    /// </summary>
    internal static class HashSetExtensions
    {
        private sealed class ByKeyComparer<T, TKey>(Func<T, TKey> getKey, IEqualityComparer<TKey> comparer) : IEqualityComparer<T>
        {
            public bool Equals(T x, T y) => comparer.Equals(getKey(x), getKey(y));

            public int GetHashCode(T obj) => comparer.GetHashCode(getKey(obj));
        }

        extension<T>(HashSet<T>)
        {
            public static HashSet<T> Create<TKey>(Func<T, TKey> getKey, IEqualityComparer<TKey> comparer) => new
            (
                new ByKeyComparer<T, TKey>(getKey, comparer)
            );
        }

        extension<T>(ImmutableHashSet<T>)
        {
            public static ImmutableHashSet<T>.Builder CreateBuilder<TKey>(Func<T, TKey> getKey, IEqualityComparer<TKey> comparer) =>
                ImmutableHashSet.CreateBuilder<T>(new ByKeyComparer<T, TKey>(getKey, comparer));
        }
    }
}
