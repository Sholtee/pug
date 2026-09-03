/********************************************************************************
* GeneratedNameAllocator.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Pug.ASTLowerer
{
    /// <summary>
    /// Allocates deterministic generated identifiers within one lowering operation.
    /// </summary>
    internal sealed class GeneratedNameAllocator
    {
        private readonly Dictionary<string, StrongBox<int>> _nextSuffixes = [];

        /// <summary>
        /// Allocates the next identifier using the reserved <c>__</c> prefix and <paramref name="prefix"/>.
        /// </summary>
        public string Allocate(string prefix)
        {
            if (!_nextSuffixes.TryGetValue(prefix, out StrongBox<int>? nextSuffix))
            {
                nextSuffix = new();
                _nextSuffixes.Add(prefix, nextSuffix);
            }

            int suffix = nextSuffix.Value++;
            return string.Concat("__", prefix, "_", suffix.ToString(CultureInfo.InvariantCulture));
        }
    }
}
