/********************************************************************************
* AsyncRenderDelegate.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Pug
{
    /// <summary>
    /// Represents an asynchronous compiled template renderer that does not require model data.
    /// </summary>
    /// <param name="output">The stream receiving UTF-8 markup. The renderer leaves it open.</param>
    /// <param name="options">The render settings, including registered filters.</param>
    /// <param name="cancellationToken">The cancellation token for this render invocation.</param>
    /// <returns>An operation representing the asynchronous render.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
    /// <remarks>Cancellation may leave partial output. Buffered output is discarded on failure; the stream remains open.</remarks>
    /// <example>
    /// <code>
    /// AsyncRenderDelegate render = new Pug.Compilation.TemplateCompiler().CompileText("h1 Hello").RenderDelegate!;
    /// await render(output, new RenderingOptions(), cancellationToken);
    /// </code>
    /// </example>
    public delegate ValueTask AsyncRenderDelegate(Stream output, RenderingOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Represents an asynchronous compiled template renderer.
    /// </summary>
    /// <typeparam name="TModel">The template model type.</typeparam>
    /// <param name="output">The <see cref="Stream"/> into which the renderer writes the output.</param>
    /// <param name="options">The strongly typed render options.</param>
    /// <param name="cancellationToken">The cancellation token for this render invocation.</param>
    /// <returns>An operation representing the asynchronous render.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
    /// <remarks>Cancellation may leave partial output. Buffered output is discarded on failure; the stream remains open.</remarks>
    public delegate ValueTask AsyncRenderDelegate<TModel>(Stream output, RenderingOptions<TModel> options, CancellationToken cancellationToken = default) where TModel : notnull;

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
        private static async ValueTask<string> RenderStringAsyncCore<TOptions>(Func<Stream, TOptions, CancellationToken, ValueTask> del, TOptions options, CancellationToken cancellationToken) where TOptions : RenderingOptions
        {
            using MemoryStream output = new();

            cancellationToken.ThrowIfCancellationRequested();
            await del(output, options, cancellationToken);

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
        /// <param name="cancellationToken">The cancellation token for this render invocation.</param>
        /// <returns>An operation whose result is the complete rendered markup.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="self"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        /// <example>
        /// <code>
        /// AsyncRenderDelegate&lt;PageData&gt; render = new Pug.Compilation.TemplateCompiler().CompileText&lt;PageData&gt;("h1= Title").RenderDelegate!;
        /// string html = await render.RenderStringAsync(new RenderingOptions&lt;PageData&gt; { Model = new PageData("Welcome") }, cancellationToken);
        /// // PageData is a public model type with a readable Title property.
        /// </code>
        /// </example>
        [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "The required typed or untyped render delegate distinguishes valid calls.")]
        public static ValueTask<string> RenderStringAsync<TModel>(this AsyncRenderDelegate<TModel> self, RenderingOptions<TModel> options, CancellationToken cancellationToken = default) where TModel : notnull => RenderStringAsyncCore
        (
            (self ?? throw new ArgumentNullException(nameof(self))).Invoke,
            options ?? throw new ArgumentNullException(nameof(options)),
            cancellationToken
        );

        /// <summary>
        /// Renders a compiled template that does not require model data to a string asynchronously.
        /// </summary>
        /// <param name="self">The compiled template renderer.</param>
        /// <param name="options">The render settings, including registered filters.</param>
        /// <param name="cancellationToken">The cancellation token for this render invocation.</param>
        /// <returns>An operation whose result is the complete rendered markup.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="self"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        /// <example>
        /// <code>
        /// AsyncRenderDelegate render = new Pug.Compilation.TemplateCompiler().CompileText("h1 Hello").RenderDelegate!;
        /// string html = await render.RenderStringAsync(new RenderingOptions(), cancellationToken);
        /// // html is "&lt;h1&gt;Hello&lt;/h1&gt;".
        /// </code>
        /// </example>
        [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "The required typed or untyped render delegate distinguishes valid calls.")]
        public static ValueTask<string> RenderStringAsync(this AsyncRenderDelegate self, RenderingOptions options, CancellationToken cancellationToken = default) => RenderStringAsyncCore
        (
            (self ?? throw new ArgumentNullException(nameof(self))).Invoke,
            options ?? throw new ArgumentNullException(nameof(options)),
            cancellationToken
        );
    }
}
