/********************************************************************************
* TemplateCompilerExtensions.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Pug.Compilation
{
    /// <summary>
    /// Adapts template sources for compilation and diagnostics through <see cref="ITemplateCompiler"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// TemplateCompiler compiler = new(CompilationOptions.Default);
    /// CompilationResult&lt;PageData&gt; page = compiler.CompileText&lt;PageData&gt;("h1= Title");
    /// </code>
    /// </example>
    public static class TemplateCompilerExtensions
    {
        extension(ITemplateCompiler compiler)
        {
            /// <summary>
            /// Compiles a template stream into a strongly typed renderer.
            /// </summary>
            /// <typeparam name="TModel">The model type. Normal accessibility rules apply unless <see cref="CompilationOptions.IgnoreAccessibility"/> is enabled.</typeparam>
            /// <param name="source">The UTF-8 source stream, read from its current position and left open. A byte-order mark can select another encoding.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Compilation diagnostics and a reusable renderer on success; the renderer is null on failure.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException"><paramref name="source"/> is not readable.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public CompilationResult<TModel> Compile<TModel>(Stream source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull
            {
                using StreamReader reader = new
                (
                    source,
                    Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: true,
                    bufferSize: 1024,
                    leaveOpen: true
                );
                return compiler.Compile<TModel>(reader, document, cancellationToken);
            }

            /// <summary>
            /// Compiles template text into a strongly typed renderer.
            /// </summary>
            /// <typeparam name="TModel">The model type. Normal accessibility rules apply unless <see cref="CompilationOptions.IgnoreAccessibility"/> is enabled.</typeparam>
            /// <param name="source">The Pug template text.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Compilation diagnostics and a reusable renderer on success; the renderer is null on failure.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public CompilationResult<TModel> CompileText<TModel>(string source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull
            {
                using StringReader reader = new(source);
                return compiler.Compile<TModel>(reader, document, cancellationToken);
            }

            /// <summary>
            /// Compiles a template file into a strongly typed renderer.
            /// </summary>
            /// <typeparam name="TModel">The model type. Normal accessibility rules apply unless <see cref="CompilationOptions.IgnoreAccessibility"/> is enabled.</typeparam>
            /// <param name="path">The template path, relative to the current directory or absolute.</param>
            /// <param name="cancellationToken">A token checked after path validation, before invoking <see cref="CompilationOptions.SourceFactory"/>, and during compilation.</param>
            /// <returns>Compilation diagnostics and a reusable renderer on success; the renderer is null on failure.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException"><paramref name="path"/> is empty or invalid.</exception>
            /// <exception cref="NotSupportedException"><paramref name="path"/> has an unsupported format.</exception>
            /// <exception cref="UnauthorizedAccessException">Access to the template is denied.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public CompilationResult<TModel> CompileFile<TModel>(string path, CancellationToken cancellationToken = default) where TModel : notnull
            {
                SourceDocument document = new(path, Path.GetFullPath(path));
                cancellationToken.ThrowIfCancellationRequested();

                using TextReader reader = compiler.Options.SourceFactory(document);
                return compiler.Compile<TModel>(reader, document, cancellationToken);
            }

            /// <summary>
            /// Checks a template stream, including C# binding, without emitting or loading a template assembly.
            /// </summary>
            /// <typeparam name="TModel">The model type. Normal accessibility rules apply unless <see cref="CompilationOptions.IgnoreAccessibility"/> is enabled.</typeparam>
            /// <param name="source">The UTF-8 source stream, read from its current position and left open. A byte-order mark can select another encoding.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Diagnostics from template checking and C# analysis. Emit-only diagnostics are excluded.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException"><paramref name="source"/> is not readable.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public TemplateDiagnostics GetDiagnostics<TModel>(Stream source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull
            {
                using StreamReader reader = new
                (
                    source,
                    Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: true,
                    bufferSize: 1024,
                    leaveOpen: true
                );
                return compiler.GetDiagnostics<TModel>(reader, document, cancellationToken);
            }

            /// <summary>
            /// Checks template text, including C# binding, without emitting or loading a template assembly.
            /// </summary>
            /// <typeparam name="TModel">The model type. Normal accessibility rules apply unless <see cref="CompilationOptions.IgnoreAccessibility"/> is enabled.</typeparam>
            /// <param name="source">The Pug template text.</param>
            /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
            /// <param name="cancellationToken">A token that can cancel the operation.</param>
            /// <returns>Diagnostics from template checking and C# analysis. Emit-only diagnostics are excluded.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public TemplateDiagnostics GetDiagnosticsText<TModel>(string source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull
            {
                using StringReader reader = new(source);
                return compiler.GetDiagnostics<TModel>(reader, document, cancellationToken);
            }

            /// <summary>
            /// Checks a template file, including C# binding, without emitting or loading a template assembly.
            /// </summary>
            /// <typeparam name="TModel">The model type. Normal accessibility rules apply unless <see cref="CompilationOptions.IgnoreAccessibility"/> is enabled.</typeparam>
            /// <param name="path">The template path, relative to the current directory or absolute.</param>
            /// <param name="cancellationToken">A token checked after path validation, before invoking <see cref="CompilationOptions.SourceFactory"/>, and during compilation.</param>
            /// <returns>Diagnostics from template checking and C# analysis. Emit-only diagnostics are excluded.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException"><paramref name="path"/> is empty or invalid.</exception>
            /// <exception cref="NotSupportedException"><paramref name="path"/> has an unsupported format.</exception>
            /// <exception cref="UnauthorizedAccessException">Access to the template is denied.</exception>
            /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
            /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
            /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
            public TemplateDiagnostics GetDiagnosticsFile<TModel>(string path, CancellationToken cancellationToken = default) where TModel : notnull
            {
                SourceDocument document = new(path, Path.GetFullPath(path));
                cancellationToken.ThrowIfCancellationRequested();

                using TextReader reader = compiler.Options.SourceFactory(document);
                return compiler.GetDiagnostics<TModel>(reader, document, cancellationToken);
            }
        }
    }
}
