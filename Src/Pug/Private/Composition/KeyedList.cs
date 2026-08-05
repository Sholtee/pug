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
        /// <summary>
        /// Returns the key selected for the supplied item.
        /// </summary>
        protected override TKey GetKeyForItem(TItem item) => getKeyForItem(item);

        /// <summary>
        /// Gets the list index of the item associated with the supplied key.
        /// </summary>
        public int IndexOfKey(TKey key) => IndexOf(this[key]);
    }
}
