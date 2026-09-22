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
    /// Keep the returned delegate for subsequent renders. Each compilation has independent state.
    /// Runtime compilation normally loads a new assembly and does not provide an unloading mechanism.
    /// <see cref="CompilationOptions.ReuseNamedRenderers"/> can reuse the first renderer loaded for a named
    /// template and model assembly through <see cref="CompilationOptions.AssemblyLoader"/>.
    /// Use source-generated templates when dynamic code generation is unavailable.
    /// </remarks>
    /// <example>
    /// <code>
    /// TemplateCompiler compiler = new(CompilationOptions.Default);
    /// RenderDelegate&lt;PageData&gt; page = compiler.CompileFile&lt;PageData&gt;("Views/Page.pug");
    /// await page(output, new Options&lt;PageData&gt; { Data = data });
    ///
    /// RenderDelegate greeting = compiler.CompileText("h1 Hello");
    /// await greeting(output, new Options());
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

        private static RenderDelegate WithoutData(RenderDelegate<object> render) => (output, options) => render
        (
            output,
            new Options<object>
            {
                Data = s_noData,
                Filters = options.Filters,
                PrettyPrint = options.PrettyPrint
            }
        );

        private RenderDelegate<TData> Compile<TData>(TextReader source, SourceDocument? document, CancellationToken cancellationToken) where TData : notnull
        {
            cancellationToken.ThrowIfCancellationRequested();

            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();

            foreach (Assembly reference in options.References)
                dependencyCollector.AddAssembly(reference);

            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                typeof(TData),
                document?.Name,
                dependencyCollector,
                codeGenerationOptions: options.CodeGeneration
            );

            bool reuseNamedRenderer = options.ReuseNamedRenderers && request.TemplatePath is not null;

            string
                typeName = $"{DocumentLowerer.Namespace.Name}.{request.GeneratedTypeName}",
                assemblyName = reuseNamedRenderer ? typeName : $"Pug.Generated.{Guid.NewGuid():N}";

            Assembly
                contextAssembly = typeof(TData).Assembly,
                assembly = reuseNamedRenderer
                    ? CompiledAssemblyCache.GetOrAdd
                    (
                        new CompiledAssemblyRequest
                        (
                            contextAssembly,
                            options.AssemblyLoader,
                            assemblyName,
                            typeName,
                            CompileAssembly
                        )
                    )
                    : CompileAssembly();

            return (RenderDelegate<TData>) Delegate.CreateDelegate
            (
                typeof(RenderDelegate<TData>),
                assembly.GetType(typeName, throwOnError: true),
                DocumentLowerer.RenderMethodName.Text,
                ignoreCase: false,
                throwOnBindFailure: true
            );

            Assembly CompileAssembly()
            {
                ComposedTemplate template = TemplateComposer.Compose(source, options.SourceFactory, document, cancellationToken);

                CompilationUnitSyntax unit = DocumentLowerer.Default.Lower
                (
                    Parser.Parse(template, cancellationToken),
                    request,
                    dependencyCollector,
                    cancellationToken
                );

                using MemoryStream image = new();

                Compiler.Emit(unit, assemblyName, dependencyCollector.References, image, cancellationToken);

                image.Seek(0, SeekOrigin.Begin);

                return options.AssemblyLoader.Load(contextAssembly, image);
            }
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
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public RenderDelegate Compile(Stream source, SourceDocument? document = null, CancellationToken cancellationToken = default) => WithoutData(Compile<object>(source, document, cancellationToken));

        /// <summary>
        /// Compiles a source stream into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TData">The model type, which must be accessible to the generated assembly.</typeparam>
        /// <param name="source">The UTF-8 source stream, read from its current position and left open. A byte-order mark can select another encoding.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer accepting <see cref="Options{TData}"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="source"/> is not readable.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public RenderDelegate<TData> Compile<TData>(Stream source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TData : notnull
        {
            using StreamReader reader = new
            (
                source,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true,
                bufferSize: 1024,
                leaveOpen: true
            );
            return Compile<TData>(reader, document, cancellationToken);
        }

        /// <summary>
        /// Compiles template text into a renderer that does not require model data.
        /// </summary>
        /// <param name="source">The Pug template text.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer that accepts non-generic render options.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public RenderDelegate CompileText(string source, SourceDocument? document = null, CancellationToken cancellationToken = default) => WithoutData(CompileText<object>(source, document, cancellationToken));

        /// <summary>
        /// Compiles template text into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TData">The model type, which must be accessible to the generated assembly.</typeparam>
        /// <param name="source">The Pug template text.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer accepting <see cref="Options{TData}"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public RenderDelegate<TData> CompileText<TData>(string source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TData : notnull
        {
            using StringReader reader = new(source);
            return Compile<TData>(reader, document, cancellationToken);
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
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public RenderDelegate CompileFile(string path, CancellationToken cancellationToken = default) => WithoutData(CompileFile<object>(path, cancellationToken));

        /// <summary>
        /// Compiles a template file into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TData">The model type, which must be accessible to the generated assembly.</typeparam>
        /// <param name="path">The template path, relative to the current directory or absolute.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>A reusable renderer accepting <see cref="Options{TData}"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="path"/> is empty or invalid.</exception>
        /// <exception cref="NotSupportedException"><paramref name="path"/> has an unsupported format.</exception>
        /// <exception cref="IOException">The template or an assembly reference cannot be read, or the path is too long.</exception>
        /// <exception cref="UnauthorizedAccessException">Access to the template is denied.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public RenderDelegate<TData> CompileFile<TData>(string path, CancellationToken cancellationToken = default) where TData : notnull
        {
            SourceDocument document = new(path, Path.GetFullPath(path));
            using TextReader reader = options.SourceFactory(document);
            return Compile<TData>(reader, document, cancellationToken);
        }
    }
}
