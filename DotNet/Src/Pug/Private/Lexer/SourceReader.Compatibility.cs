/********************************************************************************
* SourceReader.Compatibility.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
* Description: Provides .NET compatibility helpers for SourceReader.            *
********************************************************************************/
using System;
using System.Reflection;

namespace Pug.Lexer
{
    internal sealed partial class SourceReader
    {
        private delegate int IndexOfAnyExceptDelegate(ReadOnlySpan<char> span, ReadOnlySpan<char> values);

        private static readonly IndexOfAnyExceptDelegate s_indexOfAnyExcept = FindIndexOfAnyExceptMethod();

        private static IndexOfAnyExceptDelegate FindIndexOfAnyExceptMethod()
        {
            foreach (MethodInfo candidate in typeof(MemoryExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (candidate.Name is not "IndexOfAnyExcept" || candidate.GetGenericArguments() is not { Length: 1 } gas)
                    continue;

                Type spanType = typeof(ReadOnlySpan<>).MakeGenericType(gas);

                if (candidate.GetParameters() is not { Length: 2 } paramz || paramz[0].ParameterType != spanType || paramz[1].ParameterType != spanType)
                    continue;

                return (IndexOfAnyExceptDelegate) candidate
                    .MakeGenericMethod(typeof(char))
                    .CreateDelegate(typeof(IndexOfAnyExceptDelegate));
            }

            return IndexOfAnyExceptSlow;

            static int IndexOfAnyExceptSlow(ReadOnlySpan<char> span, ReadOnlySpan<char> values)
            {
                for (int index = 0; index < span.Length; index++)
                    if (values.IndexOf(span[index]) < 0)
                        return index;

                return -1;
            }
        }
    }
}
