/********************************************************************************
* RenderRequest.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Threading;

namespace Pug
{
    /// <summary>
    /// Supplies a model together with the stream and cancellation token for a render.
    /// </summary>
    /// <typeparam name="TModel">The template model type. Use <see cref="EmptyModel"/> when no model data is needed.</typeparam>
    /// <remarks>
    /// The default value is not a valid render request. Compiled renderers reject a missing output stream or model before writing output.
    /// </remarks>
    /// <example><code>await render(RenderRequest.Empty with { Output = output, CancellationToken = cancellationToken }, options);</code></example>
    public readonly struct RenderRequest<TModel> where TModel : notnull
    {
        /// <summary>Gets or initializes the destination stream. Rendering leaves it open.</summary>
        /// <exception cref="ArgumentNullException">The assigned stream is <see langword="null"/>.</exception>
        public required Stream Output
        {
            get;
            init => field = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>Gets or initializes the cancellation token for this render.</summary>
        public CancellationToken CancellationToken { get; init; }

        /// <summary>Gets or initializes the model used for this render.</summary>
        /// <exception cref="ArgumentNullException">The assigned model is <see langword="null"/>.</exception>
        public required TModel Model
        {
            get;
            init => field = value ?? throw new ArgumentNullException(nameof(value));
        }
    }

    /// <summary>
    /// Provides reusable render requests for templates without model data.
    /// </summary>
    public static class RenderRequest
    {
        /// <summary>
        /// Gets a model-less request that discards rendered output.
        /// </summary>
        /// <remarks>
        /// Uses <see cref="Stream.Null"/>, <see cref="EmptyModel.Instance"/>, and a non-cancelable token.
        /// Use a <c>with</c> expression to select an output stream or cancellation token without changing this default.
        /// </remarks>
        /// <example><code>await render(RenderRequest.Empty with { Output = output }, options);</code></example>
        public static RenderRequest<EmptyModel> Empty { get; } = new()
        {
            Output = Stream.Null,
            Model = EmptyModel.Instance
        };
    }
}
