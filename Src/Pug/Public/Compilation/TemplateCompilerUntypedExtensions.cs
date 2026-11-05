/********************************************************************************
* TemplateCompilerUntypedExtensions.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;

namespace Pug.Compilation
{
    /// <summary>
    /// Provides compilation and diagnostics for templates that do not require model data.
    /// </summary>
    /// <example>
    /// <code>
    /// TemplateCompiler compiler = new(CompilationOptions.Default);
    /// CompilationResult greeting = compiler.CompileText("h1 Hello");
    /// </code>
    /// </example>
    public static class TemplateCompilerUntypedExtensions
    {
        #region Private
        private static readonly object s_noData = new();

        private static CompilationResult WithoutData(CompilationResult<object> result)
        {
            AsyncRenderDelegate<object>? render = result.RenderDelegate;
            return new CompilationResult
            (
                result,
                render is null ? null : (output, renderingOptions, cancellationToken) => render
                (
                    output,
                    new RenderingOptions<object>
                    {
                        Model = s_noData,
                        Filters = renderingOptions.Filters,
                        PrettyPrint = renderingOptions.PrettyPrint
                    },
                    cancellationToken
                )
            );
        }
        #endregion

        extension(TemplateCompiler compiler)
        {
            /// <summary>
            /// Compiles a template reader into a renderer that does not require model data.
            /// </summary>
            /// <param name="source">The template reader, read from its current position and left open.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Compilation diagnostics and a reusable renderer on success; the renderer is null on failure.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "The required reader or stream argument distinguishes valid calls; null sources require an explicit type.")]
            public CompilationResult Compile(TextReader source, SourceDocument? document = null, CancellationToken cancellationToken = default) => WithoutData
            (
                compiler.Compile<object>(source, document, cancellationToken)
            );

            /// <summary>
            /// Compiles a template stream into a renderer that does not require model data.
            /// </summary>
            /// <param name="source">The UTF-8 source stream, read from its current position and left open. A byte-order mark can select another encoding.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Compilation diagnostics and a reusable renderer on success; the renderer is null on failure.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException"><paramref name="source"/> is not readable.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "The required reader or stream argument distinguishes valid calls; null sources require an explicit type.")]
            public CompilationResult Compile(Stream source, SourceDocument? document = null, CancellationToken cancellationToken = default) => WithoutData
            (
                compiler.Compile<object>(source, document, cancellationToken)
            );

            /// <summary>
            /// Compiles template text into a renderer that does not require model data.
            /// </summary>
            /// <param name="source">The Pug template text.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Compilation diagnostics and a reusable renderer on success; the renderer is null on failure.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public CompilationResult CompileText(string source, SourceDocument? document = null, CancellationToken cancellationToken = default) => WithoutData
            (
                compiler.CompileText<object>(source, document, cancellationToken)
            );

            /// <summary>
            /// Compiles a template file into a renderer that does not require model data.
            /// </summary>
            /// <param name="path">The template path, relative to the current directory or absolute.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Compilation diagnostics and a reusable renderer on success; the renderer is null on failure.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException"><paramref name="path"/> is empty or invalid.</exception>
            /// <exception cref="NotSupportedException"><paramref name="path"/> has an unsupported format.</exception>
            /// <exception cref="UnauthorizedAccessException">Access to the template is denied.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public CompilationResult CompileFile(string path, CancellationToken cancellationToken = default) => WithoutData
            (
                compiler.CompileFile<object>(path, cancellationToken)
            );

            /// <summary>
            /// Checks a template reader, including C# binding, without emitting or loading a template assembly.
            /// </summary>
            /// <param name="source">The template reader, read from its current position and left open.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Diagnostics from template checking and C# analysis. Emit-only diagnostics are excluded.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "The required reader or stream argument distinguishes valid calls; null sources require an explicit type.")]
            public TemplateDiagnostics GetDiagnostics(TextReader source, SourceDocument? document = null, CancellationToken cancellationToken = default) => compiler.GetDiagnostics<object>(source, document, cancellationToken);

            /// <summary>
            /// Checks a template stream, including C# binding, without emitting or loading a template assembly.
            /// </summary>
            /// <param name="source">The UTF-8 source stream, read from its current position and left open. A byte-order mark can select another encoding.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Diagnostics from template checking and C# analysis. Emit-only diagnostics are excluded.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException"><paramref name="source"/> is not readable.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            [SuppressMessage("ApiDesign", "RS0026:Do not add multiple public overloads with optional parameters", Justification = "The required reader or stream argument distinguishes valid calls; null sources require an explicit type.")]
            public TemplateDiagnostics GetDiagnostics(Stream source, SourceDocument? document = null, CancellationToken cancellationToken = default) => compiler.GetDiagnostics<object>(source, document, cancellationToken);

            /// <summary>
            /// Checks template text, including C# binding, without emitting or loading a template assembly.
            /// </summary>
            /// <param name="source">The Pug template text.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Diagnostics from template checking and C# analysis. Emit-only diagnostics are excluded.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public TemplateDiagnostics GetDiagnosticsText(string source, SourceDocument? document = null, CancellationToken cancellationToken = default) => compiler.GetDiagnosticsText<object>(source, document, cancellationToken);

            /// <summary>
            /// Checks a template file, including C# binding, without emitting or loading a template assembly.
            /// </summary>
            /// <param name="path">The template path, relative to the current directory or absolute.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Diagnostics from template checking and C# analysis. Emit-only diagnostics are excluded.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException"><paramref name="path"/> is empty or invalid.</exception>
            /// <exception cref="NotSupportedException"><paramref name="path"/> has an unsupported format.</exception>
            /// <exception cref="UnauthorizedAccessException">Access to the template is denied.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public TemplateDiagnostics GetDiagnosticsFile(string path, CancellationToken cancellationToken = default) => compiler.GetDiagnosticsFile<object>(path, cancellationToken);
        }
    }
}
