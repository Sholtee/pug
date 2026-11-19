/********************************************************************************
* IEnumerableExtensions.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Pug.Runtime
{
    using Properties;

    /// <summary>
    /// Provides helpers for enumerating runtime collection values.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public static class IEnumerableExtensions
    {
        extension(IEnumerable enumerable)
        {
            /// <summary>
            /// Enumerates the source as key/value pairs.
            /// </summary>
            /// <typeparam name="TKey">The type of each key.</typeparam>
            /// <typeparam name="TValue">The type of each value.</typeparam>
            /// <returns>
            /// Matching typed key/value pairs, dictionary entries, or <see cref="JsonObject"/> members with
            /// <see cref="string"/> keys; otherwise, sequence values paired with their zero-based
            /// <see cref="int"/> indexes.
            /// </returns>
            /// <remarks>
            /// JSON scalar wrappers use their dynamic conversion rules for the requested types.
            /// Other values retain ordinary CLR casts. JSON conversion failures propagate unchanged.
            /// </remarks>
            /// <exception cref="InvalidCastException">
            /// A dictionary key, dictionary value, or sequence value cannot be cast to the requested type.
            /// </exception>
            /// <exception cref="NotSupportedException">
            /// The source has no supported keyed representation for <typeparamref name="TKey"/>,
            /// and <typeparamref name="TKey"/> is not <see cref="int"/>.
            /// </exception>
            public IEnumerable<KeyValuePair<TKey, TValue>> Each<TKey, TValue>()
            {
                switch (enumerable)
                {
                    case IEnumerable<KeyValuePair<TKey, TValue>> pairs:
                    {
                        foreach (KeyValuePair<TKey, TValue> kvp in pairs)
                            yield return kvp;
                        break;
                    }

                    case IDictionary dict:
                    {
                        foreach (DictionaryEntry entry in dict)
                            yield return new KeyValuePair<TKey, TValue>
                            (
                                JsonObject.Cast<TKey>(entry.Key),
                                JsonObject.Cast<TValue>(entry.Value)
                            );
                        break;
                    }

                    case JsonObject jsonObject when typeof(TKey) == typeof(string):
                    {
                        foreach (KeyValuePair<string, object?> member in jsonObject)
                            yield return new KeyValuePair<TKey, TValue>
                            (
                                (TKey) (object) member.Key,
                                JsonObject.Cast<TValue>(member.Value)
                            );
                        break;
                    }

                    case IEnumerable when typeof(TKey) == typeof(int):
                    {
                        int i = 0;
                        foreach (object? entry in enumerable)
                            yield return new KeyValuePair<TKey, TValue>
                            (
                                (TKey) (object) i++,
                                JsonObject.Cast<TValue>(entry)
                            );
                        break;
                    }

                    default:
                        throw new NotSupportedException(Resources.IEnumerableExtensions_UnsupportedKeyType);
                }
            }

            /// <summary>
            /// Enumerates the source values, omitting dictionary and <see cref="JsonObject"/> keys.
            /// </summary>
            /// <typeparam name="TValue">The type of each value.</typeparam>
            /// <remarks>
            /// JSON scalar wrappers use their dynamic conversion rules for <typeparamref name="TValue"/>.
            /// Other values retain ordinary CLR casts. JSON conversion failures propagate unchanged.
            /// </remarks>
            /// <exception cref="InvalidCastException">
            /// A source value cannot be cast to <typeparamref name="TValue"/>.
            /// </exception>
            public IEnumerable<TValue> Each<TValue>()
            {
                switch (enumerable)
                {
                    case IDictionary dict:
                        enumerable = dict.Values;
                        break;

                    case JsonObject jsonObject:
                        enumerable = jsonObject.Select(static member => member.Value);
                        break;
                }

                // A static cast from object bypasses a JSON wrapper's dynamic conversion hook.
                // Keep ordinary CLR casting for other models, while JSON uses the requested type.
                foreach (object? value in enumerable)
                    yield return JsonObject.Cast<TValue>(value);
            }
        }
    }
}
