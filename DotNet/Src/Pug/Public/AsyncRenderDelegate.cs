/********************************************************************************
* AsyncRenderDelegate.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Pug
{
    /// <summary>
    /// Represents an asynchronous compiled template renderer.
    /// </summary>
    /// <typeparam name="TModel">The template model type. Use <see cref="EmptyModel"/> when no model data is needed.</typeparam>
    /// <param name="request">The output stream, model, and cancellation token for this render.</param>
    /// <param name="options">The reusable filter and formatting settings.</param>
    /// <returns>An operation representing the asynchronous render.</returns>
    /// <exception cref="OperationCanceledException">The request token is canceled.</exception>
    /// <remarks>Cancellation may leave partial output. Buffered output is discarded on failure; the stream remains open.</remarks>
    /// <exception cref="ArgumentNullException">The request's output stream or model is <see langword="null"/>.</exception>
    public delegate ValueTask AsyncRenderDelegate<TModel>(RenderRequest<TModel> request, RenderOptions options) where TModel : notnull;

    /// <summary>
    /// Provides methods for rendering compiled templates to strings.
    /// </summary>
    /// <remarks>
    /// These methods buffer the complete UTF-8 output before returning it as a string.
    /// Invoke the render delegate with an output stream when the markup does not need to be kept in memory.
    /// </remarks>
    public static class AsyncRenderDelegateExtensions
    {
        extension<TModel>(AsyncRenderDelegate<TModel> del) where TModel : notnull
        {
            /// <summary>
            /// Renders a compiled template with model data to a string asynchronously.
            /// </summary>
            /// <param name="model">The model for this render.</param>
            /// <param name="options">The reusable filter and formatting settings.</param>
            /// <param name="cancellationToken">The cancellation token for this render invocation.</param>
            /// <returns>An operation whose result is the complete rendered markup.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="del"/>, <paramref name="model"/>, or <paramref name="options"/> is <see langword="null"/>.</exception>
            /// <exception cref="OperationCanceledException">The renderer observes cancellation.</exception>
            /// <example>
            /// <code>
            /// using Pug.Compilation;
            ///
            /// AsyncRenderDelegate&lt;PageData&gt; render = new TemplateCompiler(CompilationOptions.Default).CompileText&lt;PageData&gt;("h1= Title").RenderDelegate!;
            /// string html = await render.RenderStringAsync(new PageData("Welcome"), RenderOptions.Default, cancellationToken);
            /// // PageData is a public model type with a readable Title property.
            /// </code>
            /// </example>
            public async ValueTask<string> RenderStringAsync(TModel model, RenderOptions options, CancellationToken cancellationToken = default)
            {
                if (del is null)
                    throw new ArgumentNullException(nameof(del));

                if (options is null)
                    throw new ArgumentNullException(nameof(options));

                if (model is null)
                    throw new ArgumentNullException(nameof(model));

                using MemoryStream output = new();

                await del
                (
                    new RenderRequest<TModel>
                    {
                        Output = output,
                        Model = model,
                        CancellationToken = cancellationToken
                    },
                    options
                )
                .ConfigureAwait(false);

                return Encoding.UTF8.GetString
                (
                    output.GetBuffer(),
                    0,
                    checked((int) output.Length)
                );
            }
        }
    }
}
