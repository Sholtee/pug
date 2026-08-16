/********************************************************************************
* KeyedList.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Pug.Internals
{
    /// <summary>
    /// Provides ordered list semantics with dictionary-backed lookup by a key selected from each item.
    /// </summary>
    internal sealed class KeyedList<TKey, TItem>(Func<TItem, TKey> getKeyForItem, IEqualityComparer<TKey>? comparer = null) : KeyedCollection<TKey, TItem>(comparer, dictionaryCreationThreshold: 0) where TKey : notnull
    {
        protected override TKey GetKeyForItem(TItem item) => getKeyForItem(item);

        public int IndexOfKey(TKey key) => IndexOf(this[key]);
    }
}
