/********************************************************************************
* RenderDelegate.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Threading.Tasks;

namespace Pug
{
    /// <summary>
    /// Represents a compiled template renderer.
    /// </summary>
    /// <typeparam name="TData">The template data type.</typeparam>
    /// <param name="output">The <see cref="Stream"/> into which the renderer writes the output.</param>
    /// <param name="options">The strongly typed render options.</param>
    /// <returns>An operation representing the asynchronous render.</returns>
    public delegate ValueTask RenderDelegate<TData>(Stream output, Options<TData> options) where TData : notnull;
}
