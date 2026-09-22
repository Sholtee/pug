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
    /// Represents a compiled template renderer that does not require model data.
    /// </summary>
    /// <param name="output">The stream receiving UTF-8 markup. The renderer leaves it open.</param>
    /// <param name="options">The render settings, including registered filters.</param>
    /// <returns>An operation representing the asynchronous render.</returns>
    /// <example>
    /// <code>
    /// RenderDelegate render = new Pug.Compilation.TemplateCompiler().CompileText("h1 Hello");
    /// await render(output, new RenderingOptions());
    /// </code>
    /// </example>
    public delegate ValueTask RenderDelegate(Stream output, RenderingOptions options);

    /// <summary>
    /// Represents a compiled template renderer.
    /// </summary>
    /// <typeparam name="TModel">The template model type.</typeparam>
    /// <param name="output">The <see cref="Stream"/> into which the renderer writes the output.</param>
    /// <param name="options">The strongly typed render options.</param>
    /// <returns>An operation representing the asynchronous render.</returns>
    public delegate ValueTask RenderDelegate<TModel>(Stream output, RenderingOptions<TModel> options) where TModel : notnull;
}
