/********************************************************************************
* TemplateSourceResolutionException.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an expected failure while resolving an included template source.
    /// </summary>
    internal sealed class TemplateSourceResolutionException(Exception innerException) : Exception(innerException.Message, innerException) { }
}
