/********************************************************************************
* RenderDelegate.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Threading.Tasks;

namespace Pug
{
    /// <summary>
    /// Represents a compiled template renderer.
    /// </summary>
    /// <typeparam name="TData">The template data type.</typeparam>
    /// <param name="options">The strongly typed render options.</param>
    /// <returns>An operation representing the asynchronous render.</returns>
    public delegate ValueTask RenderDelegate<TData>(Options<TData> options) where TData : notnull;
}
