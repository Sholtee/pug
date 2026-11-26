/********************************************************************************
* CompilationResult.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Pug.Compilation
{
    /// <summary>
    /// Contains compilation diagnostics and a strongly typed renderer.
    /// </summary>
    /// <typeparam name="TModel">The model type accepted by the renderer.</typeparam>
    public sealed class CompilationResult<TModel> : TemplateDiagnostics where TModel : notnull
    {
        internal CompilationResult(DiagnosticBag diagnostics, AsyncRenderDelegate<TModel>? renderDelegate) : base(diagnostics) => RenderDelegate = renderDelegate;

        /// <summary>
        /// Creates a successful compilation result with the supplied diagnostics and renderer.
        /// </summary>
        /// <param name="diagnostics">The diagnostics in reporting order.</param>
        /// <param name="renderDelegate">The renderer to return to the caller.</param>
        /// <exception cref="ArgumentNullException"><paramref name="renderDelegate"/> is <see langword="null"/>.</exception>
        public CompilationResult(IEnumerable<Diagnostic> diagnostics, AsyncRenderDelegate<TModel> renderDelegate) : base(diagnostics) => RenderDelegate = renderDelegate;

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
