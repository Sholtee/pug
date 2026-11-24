/********************************************************************************
* InputPathComparer.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;

namespace Pug.Compiler
{
    /// <summary>
    /// Compares normalized paths for the template and provider assembly caches using each directory's case rules.
    /// </summary>
    /// <remarks>
    /// On a case-insensitive filesystem, <c>Filters.dll</c> and <c>FILTERS.dll</c> can open the same assembly.
    /// Reusing its cache entry avoids loading the provider in two contexts and registering its filters twice.
    /// On a case-sensitive filesystem, <c>page.pug</c> and <c>PAGE.pug</c> can contain different templates
    /// and need separate cache entries. The same distinction can occur in a parent directory, as with
    /// <c>views/page.pug</c> and <c>Views/page.pug</c>.
    /// </remarks>
    internal sealed class InputPathComparer : IEqualityComparer<string>
    {
        /// <summary>
        /// Checks whether a directory lists both exact spellings as separate entries.
        /// </summary>
        private static bool HasBothSpellings(string parent, string name, string otherName)
        {
            bool
                foundName = false,
                foundOtherName = false;

            foreach (string entry in Directory.EnumerateFileSystemEntries(parent))
            {
                string spelling = Path.GetFileName(entry);

                if ((foundName |= spelling == name) && (foundOtherName |= spelling == otherName))
                    return true;
            }

            return false;
        }

        public static InputPathComparer Instance { get; } = new();

        public bool Equals(string? x, string? y)
        {
            if (x == y)
                return true;

            if (!string.Equals(x, y, StringComparison.OrdinalIgnoreCase) || !File.Exists(x) || !File.Exists(y))
                return false;

            while
            (
                x != y &&
                Path.GetDirectoryName(x) is string parent &&
                Path.GetDirectoryName(y) is string otherParent
            )
            {
                string name = Path.GetFileName(x), otherName = Path.GetFileName(y);
                if (name != otherName && HasBothSpellings(parent, name, otherName))
                    return false;

                x = parent;
                y = otherParent;
            }
            return true;
        }

        public int GetHashCode(string obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }
}
