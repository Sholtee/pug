/********************************************************************************
* IDictionaryExtensions.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Pug.Internals
{
    /// <summary>
    /// Provides convenience methods for non-generic dictionaries.
    /// </summary>
    /// <remarks>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Pug.Internals members are not public API; public accessibility is required by generated code.")]
    public static class IDictionaryExtensions
    {
        extension(IDictionary dict)
        {
            /// <summary>
            /// Gets the value associated with the specified key.
            /// </summary>
            /// <param name="key">The key whose value to get.</param>
            /// <param name="value">
            /// When this method returns, the value associated with <paramref name="key"/> if the key was found;
            /// otherwise, <see langword="null"/>.
            /// </param>
            /// <returns>
            /// <see langword="true"/> if <paramref name="key"/> exists in the dictionary; otherwise,
            /// <see langword="false"/>.
            /// </returns>
            /// <remarks>A key associated with a <see langword="null"/> value is considered present.</remarks>
            public bool TryGetValue(object key, out object? value) => (value = dict[key]) is not null || dict.Contains(key);
        }
    }
}
