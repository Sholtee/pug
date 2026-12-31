/********************************************************************************
* InvalidOperationExceptionExtensions.cs                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;

namespace Pug.Tooling.Cli
{
    using Properties;

    /// <summary>
    /// Extends <see cref="InvalidOperationException"/> for localized error reporting in the command-line renderer.
    /// </summary>
    internal static class InvalidOperationExceptionExtensions
    {
        extension(InvalidOperationException)
        {
            [DoesNotReturn]
            public static void Throw(string message) => throw new InvalidOperationException(message);

            [DoesNotReturn]
            public static void Throw(string format, params object[] arguments) => throw new InvalidOperationException
            (
                string.Format(Resources.Culture, format, arguments)
            );
        }
    }
}
