/********************************************************************************
* StringExtensions.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.TestUtilities
{
    /// <summary>
    /// Extends <see cref="string"/> for comparing test output across platforms.
    /// </summary>
    internal static class StringExtensions
    {
        private static readonly string[] s_lineEndings = ["\r\n", "\r"];

        public static string NormalizeLineEndings(this string value) => string.Join
        (
            "\n",
            value.Split(s_lineEndings, StringSplitOptions.None)
        );
    }
}
