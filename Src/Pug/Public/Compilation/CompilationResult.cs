/********************************************************************************
* CompilationResult.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;

namespace Pug.Compilation
{
    /// <summary>
    /// Contains compilation diagnostics and a renderer that does not require model data.
    /// </summary>
    public sealed class CompilationResult : TemplateDiagnostics
    {
        internal CompilationResult(TemplateDiagnostics diagnostics, AsyncRenderDelegate? renderDelegate) : base(diagnostics) => RenderDelegate = renderDelegate;

        /// <summary>
        /// Gets the reusable renderer, or <see langword="null"/> when compilation failed.
        /// </summary>
        public AsyncRenderDelegate? RenderDelegate { get; }

        /// <summary>
        /// Gets whether compilation succeeded and <see cref="RenderDelegate"/> is available.
        /// </summary>
        [MemberNotNullWhen(true, nameof(RenderDelegate))]
        public override bool IsSuccess => RenderDelegate is not null;
    }

    /// <summary>
    /// Contains compilation diagnostics and a strongly typed renderer.
    /// </summary>
    /// <typeparam name="TModel">The model type accepted by the renderer.</typeparam>
    public sealed class CompilationResult<TModel> : TemplateDiagnostics where TModel : notnull
    {
        internal CompilationResult(DiagnosticBag diagnostics, AsyncRenderDelegate<TModel>? renderDelegate) : base(diagnostics) => RenderDelegate = renderDelegate;

        /// <summary>
        /// Gets the reusable renderer, or <see langword="null"/> when compilation failed.
        /// </summary>
        public AsyncRenderDelegate<TModel>? RenderDelegate { get; }

        /// <summary>
        /// Gets whether compilation succeeded and <see cref="RenderDelegate"/> is available.
        /// </summary>
        [MemberNotNullWhen(true, nameof(RenderDelegate))]
        public override bool IsSuccess => RenderDelegate is not null;
    }
}
