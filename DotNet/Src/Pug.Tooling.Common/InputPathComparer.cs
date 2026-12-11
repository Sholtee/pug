/********************************************************************************
* InputPathComparer.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;

namespace Pug.Tooling.Common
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
        public static InputPathComparer Instance { get; } = new();

        public bool Equals(string? x, string? y)
        {
            // Identical paths compare equal even when the file is missing.
            if (x == y)
                return true;

            // Case rules can vary by directory on the same OS. For example, compare
            // Home.pug and home.pug in one directory.
            //
            // Both pass File.Exists?   Exact spellings in the listing   Equal?
            // No                       Listing skipped                  No
            // Yes                      Both                             No
            // Yes                      At most one                      Yes
            if (!string.Equals(x, y, StringComparison.OrdinalIgnoreCase) || !File.Exists(x) || !File.Exists(y))
                return false;

            // Check each component up to the common parent. Views and views may be separate
            // directories even when both files have exactly the same name.
            while
            (
                x != y &&
                Path.GetDirectoryName(x) is string parent &&
                Path.GetDirectoryName(y) is string otherParent
            )
            {
                string
                    name = Path.GetFileName(x),
                    otherName = Path.GetFileName(y);

                if (name != otherName)
                {
                    bool
                        foundName = false,
                        foundOtherName = false;

                    foreach (string entry in Directory.EnumerateFileSystemEntries(parent))
                    {
                        string spelling = Path.GetFileName(entry);

                        foundName |= spelling == name;
                        foundOtherName |= spelling == otherName;

                        if (foundName && foundOtherName)
                            return false;
                    }
                }

                x = parent;
                y = otherParent;
            }

            return true;
        }

        // The template and assembly caches use this hash to choose a dictionary bucket.
        // Case variants must reach the same bucket so Equals can decide whether they share a key.
        public int GetHashCode(string obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }
}
