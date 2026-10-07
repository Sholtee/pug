/********************************************************************************
* AsyncRenderDelegate.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Pug
{
    /// <summary>
    /// Represents an asynchronous compiled template renderer that does not require model data.
    /// </summary>
    /// <param name="output">The stream receiving UTF-8 markup. The renderer leaves it open.</param>
    /// <param name="options">The render settings, including registered filters.</param>
    /// <returns>An operation representing the asynchronous render.</returns>
    /// <example>
    /// <code>
    /// AsyncRenderDelegate render = new Pug.Compilation.TemplateCompiler().CompileText("h1 Hello");
    /// await render(output, new RenderingOptions());
    /// </code>
    /// </example>
    public delegate ValueTask AsyncRenderDelegate(Stream output, RenderingOptions options);

    /// <summary>
    /// Represents an asynchronous compiled template renderer.
    /// </summary>
    /// <typeparam name="TModel">The template model type.</typeparam>
    /// <param name="output">The <see cref="Stream"/> into which the renderer writes the output.</param>
    /// <param name="options">The strongly typed render options.</param>
    /// <returns>An operation representing the asynchronous render.</returns>
    public delegate ValueTask AsyncRenderDelegate<TModel>(Stream output, RenderingOptions<TModel> options) where TModel : notnull;

    /// <summary>
    /// Provides methods for rendering compiled templates to strings.
    /// </summary>
    /// <remarks>
    /// These methods buffer the complete UTF-8 output before returning it as a string.
    /// Invoke the render delegate with an output stream when the markup does not need to be kept in memory.
    /// </remarks>
    public static class AsyncRenderDelegateExtensions
    {
        #region Private
        private static async ValueTask<string> RenderStringAsyncCore<TOptions>(Func<Stream, TOptions, ValueTask> del, TOptions options) where TOptions : RenderingOptions
        {
            using MemoryStream output = new();

            await del(output, options);

            return Encoding.UTF8.GetString
            (
                output.GetBuffer(),
                0,
                checked((int) output.Length)
            );
        }
        #endregion

        /// <summary>
        /// Renders a compiled template with model data to a string asynchronously.
        /// </summary>
        /// <typeparam name="TModel">The template model type.</typeparam>
        /// <param name="self">The compiled template renderer.</param>
        /// <param name="options">The model and render settings, including registered filters.</param>
        /// <returns>An operation whose result is the complete rendered markup.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="self"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
        /// <example>
        /// <code>
        /// AsyncRenderDelegate&lt;PageData&gt; render = new Pug.Compilation.TemplateCompiler().CompileText&lt;PageData&gt;("h1= Title");
        /// string html = await render.RenderStringAsync(new RenderingOptions&lt;PageData&gt; { Model = new PageData("Welcome") });
        /// // PageData is a public model type with a readable Title property.
        /// </code>
        /// </example>
        public static ValueTask<string> RenderStringAsync<TModel>(this AsyncRenderDelegate<TModel> self, RenderingOptions<TModel> options) where TModel : notnull => RenderStringAsyncCore
        (
            (self ?? throw new ArgumentNullException(nameof(self))).Invoke,
            options ?? throw new ArgumentNullException(nameof(options))
        );

        /// <summary>
        /// Renders a compiled template that does not require model data to a string asynchronously.
        /// </summary>
        /// <param name="self">The compiled template renderer.</param>
        /// <param name="options">The render settings, including registered filters.</param>
        /// <returns>An operation whose result is the complete rendered markup.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="self"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
        /// <example>
        /// <code>
        /// AsyncRenderDelegate render = new Pug.Compilation.TemplateCompiler().CompileText("h1 Hello");
        /// string html = await render.RenderStringAsync(new RenderingOptions());
        /// // html is "&lt;h1&gt;Hello&lt;/h1&gt;".
        /// </code>
        /// </example>
        public static ValueTask<string> RenderStringAsync(this AsyncRenderDelegate self, RenderingOptions options) => RenderStringAsyncCore
        (
            (self ?? throw new ArgumentNullException(nameof(self))).Invoke,
            options ?? throw new ArgumentNullException(nameof(options))
        );
    }
}
