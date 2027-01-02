/********************************************************************************
* GeneratedNameAllocator.cs                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Pug.ASTLowerer
{
    /// <summary>
    /// Allocates deterministic generated identifiers within one lowering operation.
    /// </summary>
    internal sealed class GeneratedNameAllocator(CodeGenerationOptions codeGeneration)
    {
        private readonly Dictionary<string, StrongBox<int>> _nextSuffixes = [];

        /// <summary>
        /// Allocates the next identifier using the configured prefix and <paramref name="name"/>.
        /// </summary>
        public string Allocate(string name)
        {
            if (!_nextSuffixes.TryGetValue(name, out StrongBox<int>? nextSuffix))
            {
                nextSuffix = new StrongBox<int>();
                _nextSuffixes.Add(name, nextSuffix);
            }

            int suffix = nextSuffix.Value++;
            return codeGeneration.CreateInternalVariableName
            (
                string.Concat(name, "_", suffix.ToString(CultureInfo.InvariantCulture))
            );
        }
    }
}
