/********************************************************************************
* HashSetExtensions.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug
{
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
    }
}
