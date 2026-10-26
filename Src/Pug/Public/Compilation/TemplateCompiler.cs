/********************************************************************************
* TemplateCompiler.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Compilation
{
    using ASTLowerer;
    using Composition;
    using Exceptions;
    using Parser;

    /// <summary>
    /// Compiles Pug templates into reusable render delegates.
    /// </summary>
    /// <remarks>
    /// Keep the returned delegate for subsequent renders. Each compilation selects its references independently.
    /// Reusing a compiler also reuses framework and application assembly metadata. Assembly files must remain unchanged for the
    /// lifetime of the compiler; use a new compiler with matching loaded assemblies after replacing those files.
    /// Included and extended templates reuse cached sources and completed include fragments.
    /// All referenced sources, including raw and filtered includes, must remain unchanged for the compiler's lifetime;
    /// create a new compiler after changing those sources.
    /// Each compilation loads a new assembly.
    /// Use source-generated templates when dynamic code generation is unavailable.
    /// </remarks>
    /// <example>
    /// <code>
    /// TemplateCompiler compiler = new(CompilationOptions.Default);
    /// AsyncRenderDelegate&lt;PageData&gt; page = compiler.CompileFile&lt;PageData&gt;("Views/Page.pug");
    /// await page(output, new RenderingOptions&lt;PageData&gt; { Model = data });
    ///
    /// AsyncRenderDelegate greeting = compiler.CompileText("h1 Hello");
    /// await greeting(output, new RenderingOptions());
    /// </code>
    /// </example>
    /// <remarks>
    /// Creates a compiler with a snapshot of the supplied settings.
    /// </remarks>
    /// <param name="options">Compilation settings.</param>
    public sealed class TemplateCompiler(CompilationOptions options)
    {
        #region Private
        private static readonly object s_noData = new();

        private readonly AssemblyReferenceProvider _assemblyReferenceProvider = new(options.AssemblyLoader);

        private readonly TemplateCompositionCache _compositionCache = new();

        private readonly CSharpParseOptions _parseOptions = new(options.ParsedLanguageVersion);

        private static AsyncRenderDelegate WithoutData(AsyncRenderDelegate<object> render) => (output, options) => render
        (
            output,
            new RenderingOptions<object>
            {
                Model = s_noData,
                Filters = options.Filters,
                PrettyPrint = options.PrettyPrint
            }
        );

        private AsyncRenderDelegate<TModel> Compile<TModel>(TextReader source, SourceDocument? document, CancellationToken cancellationToken) where TModel : notnull
        {
            cancellationToken.ThrowIfCancellationRequested();

            DependencyCollector dependencyCollector = new(_assemblyReferenceProvider);

            foreach (Assembly reference in options.References)
                dependencyCollector.AddAssembly(reference);

            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                typeof(TModel),
                document?.Name,
                dependencyCollector,
                codeGenerationOptions: options.CodeGeneration
            );

            ComposedTemplate composition = TemplateComposer.Compose
            (
                document,
                source,
                options.SourceFactory,
                _compositionCache,
                _parseOptions,
                cancellationToken
            );

            if (composition.Tokens is null)
                throw SourceException.FromDiagnostics(composition.Diagnostics);

            DiagnosticBag diagnostics = [.. composition.Diagnostics];
            Document? parsed = Parser.Parse(composition, diagnostics, cancellationToken);

            if (parsed is null)
                throw SourceException.FromDiagnostics(diagnostics.ToReadOnlyList());

            CompilationUnitSyntax unit = DocumentLowerer.Default.Lower
            (
                parsed,
                request,
                dependencyCollector,
                cancellationToken
            );

            using MemoryStream image = new();

            Compiler.Emit
            (
                unit,
                $"Pug.Generated.{Guid.NewGuid():N}",
                dependencyCollector.MetadataReferences,
                _parseOptions,
                image,
                cancellationToken
            );

            image.Seek(0, SeekOrigin.Begin);

            Assembly assembly = options.AssemblyLoader.Load(typeof(TModel).Assembly, image);

            return (AsyncRenderDelegate<TModel>) Delegate.CreateDelegate
            (
                typeof(AsyncRenderDelegate<TModel>),
                assembly.GetType
                (
                    $"{DocumentLowerer.Namespace.Name}.{request.GeneratedTypeName}",
                    throwOnError: true
                ),
                DocumentLowerer.RenderMethodName.Text,
                ignoreCase: false,
                throwOnBindFailure: true
            );
        }
        #endregion

        /// <summary>
        /// Compiles a source stream into a renderer that does not require model data.
        /// </summary>
        /// <param name="source">The UTF-8 source stream, read from its current position and left open. A byte-order mark can select another encoding.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer that accepts non-generic render options.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="source"/> is not readable.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors. Include and inheritance resolution failures are reported in diagnostics without retaining the underlying exception.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public AsyncRenderDelegate Compile(Stream source, SourceDocument? document = null, CancellationToken cancellationToken = default) => WithoutData(Compile<object>(source, document, cancellationToken));

        /// <summary>
        /// Compiles a source stream into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TModel">The model type, which must be accessible to the generated assembly.</typeparam>
        /// <param name="source">The UTF-8 source stream, read from its current position and left open. A byte-order mark can select another encoding.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer accepting <see cref="RenderingOptions{TModel}"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="source"/> is not readable.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors. Include and inheritance resolution failures are reported in diagnostics without retaining the underlying exception.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public AsyncRenderDelegate<TModel> Compile<TModel>(Stream source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull
        {
            using StreamReader reader = new
            (
                source,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true,
                bufferSize: 1024,
                leaveOpen: true
            );
            return Compile<TModel>(reader, document, cancellationToken);
        }

        /// <summary>
        /// Compiles template text into a renderer that does not require model data.
        /// </summary>
        /// <param name="source">The Pug template text.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer that accepts non-generic render options.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors. Include and inheritance resolution failures are reported in diagnostics without retaining the underlying exception.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public AsyncRenderDelegate CompileText(string source, SourceDocument? document = null, CancellationToken cancellationToken = default) => WithoutData(CompileText<object>(source, document, cancellationToken));

        /// <summary>
        /// Compiles template text into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TModel">The model type, which must be accessible to the generated assembly.</typeparam>
        /// <param name="source">The Pug template text.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer accepting <see cref="RenderingOptions{TModel}"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors. Include and inheritance resolution failures are reported in diagnostics without retaining the underlying exception.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public AsyncRenderDelegate<TModel> CompileText<TModel>(string source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull
        {
            using StringReader reader = new(source);
            return Compile<TModel>(reader, document, cancellationToken);
        }

        /// <summary>
        /// Compiles a template file into a renderer that does not require model data.
        /// </summary>
        /// <param name="path">The template path, relative to the current directory or absolute.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer that accepts non-generic render options.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="path"/> is empty or invalid.</exception>
        /// <exception cref="NotSupportedException"><paramref name="path"/> has an unsupported format.</exception>
        /// <exception cref="IOException">The template or an assembly reference cannot be read, or the path is too long.</exception>
        /// <exception cref="UnauthorizedAccessException">Access to the template is denied.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors. Include and inheritance resolution failures are reported in diagnostics without retaining the underlying exception.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public AsyncRenderDelegate CompileFile(string path, CancellationToken cancellationToken = default) => WithoutData(CompileFile<object>(path, cancellationToken));

        /// <summary>
        /// Compiles a template file into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TModel">The model type, which must be accessible to the generated assembly.</typeparam>
        /// <param name="path">The template path, relative to the current directory or absolute.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer accepting <see cref="RenderingOptions{TModel}"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="path"/> is empty or invalid.</exception>
        /// <exception cref="NotSupportedException"><paramref name="path"/> has an unsupported format.</exception>
        /// <exception cref="IOException">The template or an assembly reference cannot be read, or the path is too long.</exception>
        /// <exception cref="UnauthorizedAccessException">Access to the template is denied.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors. Include and inheritance resolution failures are reported in diagnostics without retaining the underlying exception.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public AsyncRenderDelegate<TModel> CompileFile<TModel>(string path, CancellationToken cancellationToken = default) where TModel : notnull
        {
            SourceDocument document = new(path, Path.GetFullPath(path));
            using TextReader reader = options.SourceFactory(document);
            return Compile<TModel>(reader, document, cancellationToken);
        }
    }
}
