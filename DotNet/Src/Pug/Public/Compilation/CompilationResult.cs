/********************************************************************************
* CompilationResult.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
        internal CompilationResult(DiagnosticBag diagnostics, AsyncRenderDelegate<TModel>? renderDelegate, SourceDocument? entryDocument, string? outputExtension = null) : base(diagnostics, entryDocument, typeof(TModel))
        {
            RenderDelegate = renderDelegate;
            OutputExtension = outputExtension;
        }

        /// <summary>
        /// Creates a successful compilation result for the specified entry document.
        /// </summary>
        /// <param name="diagnostics">The diagnostics in reporting order.</param>
        /// <param name="renderDelegate">The renderer to return to the caller.</param>
        /// <param name="entryDocument">The entry document, or <see langword="null"/> for anonymous input.</param>
        /// <exception cref="ArgumentNullException"><paramref name="diagnostics"/> is <see langword="null"/>.</exception>
        public CompilationResult(IEnumerable<Diagnostic> diagnostics, AsyncRenderDelegate<TModel> renderDelegate, SourceDocument? entryDocument) : base(diagnostics, entryDocument, typeof(TModel)) => RenderDelegate = renderDelegate;

        /// <summary>
        /// Gets the reusable renderer, or <see langword="null"/> when compilation failed.
        /// </summary>
        public AsyncRenderDelegate<TModel>? RenderDelegate { get; }

        /// <summary>
        /// Gets the suggested filename extension for the composed template, including the leading dot.
        /// Returns <see langword="null"/> if compilation failed or the result was constructed manually.
        /// </summary>
        /// <example>
        /// <code>
        /// TemplateCompiler compiler = new(CompilationOptions.Default);
        /// string? extension = compiler.CompileText&lt;EmptyModel&gt;("svg").OutputExtension; // ".svg"
        /// </code>
        /// </example>
        public string? OutputExtension { get; }

        /// <summary>
        /// Gets whether compilation succeeded and <see cref="RenderDelegate"/> is available.
        /// </summary>
        [MemberNotNullWhen(true, nameof(RenderDelegate))]
        public override bool IsSuccess => RenderDelegate is not null;
    }
}
