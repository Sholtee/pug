/********************************************************************************
* TemplatePath.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Text;

namespace Pug.SourceGeneration
{
    /// <summary>
    /// Defines the path normalization and comparison policy shared by registered sources and dependency tracking.
    /// </summary>
    internal static class TemplatePath
    {
        /// <summary>
        /// Gets the platform-specific comparer for normalized template paths.
        /// </summary>
        public static StringComparer Comparer { get; } = Path.DirectorySeparatorChar is '\\'
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;

        /// <summary>
        /// Normalizes a template path relative to the supplied base directory.
        /// </summary>
        public static string Normalize(string baseDirectory, string path) => Path
            .GetFullPath
            (
                Path.Combine
                (
                    baseDirectory,
                    path.Replace('\\', Path.DirectorySeparatorChar)
                )
            )
            .Normalize(NormalizationForm.FormC);
    }
}
