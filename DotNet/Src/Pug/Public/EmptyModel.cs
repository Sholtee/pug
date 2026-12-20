/********************************************************************************
* EmptyModel.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug
{
    /// <summary>
    /// Represents the model for templates that do not require model data.
    /// </summary>
    /// <example><code>string html = await render.RenderStringAsync(EmptyModel.Instance, options);</code></example>
    public sealed class EmptyModel
    {
        private EmptyModel()
        {
        }

        /// <summary>
        /// Gets the shared empty model instance.
        /// </summary>
        public static EmptyModel Instance { get; } = new();
    }
}
