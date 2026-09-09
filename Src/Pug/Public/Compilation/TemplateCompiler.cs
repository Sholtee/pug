/********************************************************************************
* TemplateCompiler.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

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
    /// Runtime compilation loads a new assembly and does not provide an unloading mechanism.
    /// Use source-generated templates when dynamic code generation is unavailable.
    /// </remarks>
    /// <example>
    /// <code>
    /// TemplateCompiler compiler = new();
    /// RenderDelegate&lt;PageData&gt; page = compiler.CompileFile&lt;PageData&gt;("Views/Page.pug");
    /// await page(output, new Options&lt;PageData&gt;(data));
    ///
    /// RenderDelegate greeting = compiler.CompileText("h1 Hello");
    /// await greeting(output, new Options());
    /// </code>
    /// </example>
    /// <remarks>
    /// Creates a compiler with a snapshot of the supplied settings.
    /// </remarks>
    /// <param name="options">Compilation settings, or <see langword="null"/> to use the defaults.</param>
    public sealed class TemplateCompiler(CompilationOptions? options = null)
    {
        #region Private
        private static readonly object s_noData = new();

        private readonly Assembly[] _references = options?.References.ToArray() ?? [];

        private readonly Func<SourceDocument, TextReader>? _sourceFactory = options?.SourceFactory;

        private readonly DocumentLowerer _documentLowerer = new();

        private static RenderDelegate WithoutData(RenderDelegate<object> render) => (output, options) =>
        {
            if (options is null)
                throw new ArgumentNullException(nameof(options));

            return render(output, new Options<object>(s_noData, options));
        };

        private RenderDelegate<TData> Compile<TData>(TextReader source, SourceDocument? document) where TData : notnull
        {
            Document template = new Parser
            (
                TemplateComposer.Compose(source, document, _sourceFactory)
            ).Parse();

            CompilationContext context = CompilationContext.CreateDefault();

            foreach (Assembly reference in _references)
                context.AddAssembly(reference);

            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(TData), document?.Name, context);

            CompilationUnitSyntax compilationUnit = _documentLowerer.Lower(template, request, context);

            using MemoryStream image = new();

            Compiler.Emit
            (
                compilationUnit,
                $"Pug.Generated.{Guid.NewGuid():N}",
                context.References,
                image
            );

            return (RenderDelegate<TData>) Assembly
                .Load(image.ToArray())
                .GetType($"{DocumentLowerer.Namespace.Name}.{request.GeneratedTypeName}", throwOnError: true)
                .GetMethod(DocumentLowerer.RenderMethodName.Text, BindingFlags.Public | BindingFlags.Static)
                .CreateDelegate(typeof(RenderDelegate<TData>));
        }

        #endregion

        /// <summary>
        /// Compiles a source stream into a renderer that does not require model data.
        /// </summary>
        /// <param name="source">The UTF-8 source stream, read from its current position and left open. A byte-order mark can select another encoding.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <returns>A reusable renderer that accepts non-generic render options.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="source"/> is not readable.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
        public RenderDelegate Compile(Stream source, SourceDocument? document = null) => WithoutData(Compile<object>(source, document));

        /// <summary>
        /// Compiles a source stream into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TData">The model type, which must be accessible to the generated assembly.</typeparam>
        /// <param name="source">The UTF-8 source stream, read from its current position and left open. A byte-order mark can select another encoding.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <returns>A reusable renderer accepting <see cref="Options{TData}"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="source"/> is not readable.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
        public RenderDelegate<TData> Compile<TData>(Stream source, SourceDocument? document = null) where TData : notnull
        {
            using StreamReader reader = new
            (
                source,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true,
                bufferSize: 1024,
                leaveOpen: true
            );
            return Compile<TData>(reader, document);
        }

        /// <summary>
        /// Compiles template text into a renderer that does not require model data.
        /// </summary>
        /// <param name="source">The Pug template text.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <returns>A reusable renderer that accepts non-generic render options.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
        public RenderDelegate CompileText(string source, SourceDocument? document = null) => WithoutData(CompileText<object>(source, document));

        /// <summary>
        /// Compiles template text into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TData">The model type, which must be accessible to the generated assembly.</typeparam>
        /// <param name="source">The Pug template text.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <returns>A reusable renderer accepting <see cref="Options{TData}"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">An included source or an assembly reference cannot be read.</exception>
        public RenderDelegate<TData> CompileText<TData>(string source, SourceDocument? document = null) where TData : notnull
        {
            using StringReader reader = new(source);
            return Compile<TData>(reader, document);
        }

        /// <summary>
        /// Compiles a template file into a renderer that does not require model data.
        /// </summary>
        /// <param name="path">The template path, relative to the current directory or absolute.</param>
        /// <returns>A reusable renderer that accepts non-generic render options.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="path"/> is empty or invalid.</exception>
        /// <exception cref="NotSupportedException"><paramref name="path"/> has an unsupported format.</exception>
        /// <exception cref="IOException">The template or an assembly reference cannot be read, or the path is too long.</exception>
        /// <exception cref="UnauthorizedAccessException">Access to the template is denied.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        public RenderDelegate CompileFile(string path) => WithoutData(CompileFile<object>(path));

        /// <summary>
        /// Compiles a template file into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TData">The model type, which must be accessible to the generated assembly.</typeparam>
        /// <param name="path">The template path, relative to the current directory or absolute.</param>
        /// <returns>A reusable renderer accepting <see cref="Options{TData}"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="path"/> is empty or invalid.</exception>
        /// <exception cref="NotSupportedException"><paramref name="path"/> has an unsupported format.</exception>
        /// <exception cref="IOException">The template or an assembly reference cannot be read, or the path is too long.</exception>
        /// <exception cref="UnauthorizedAccessException">Access to the template is denied.</exception>
        /// <exception cref="SourceException">The template or one of its dependencies produces one or more source errors.</exception>
        /// <exception cref="CompilationException">Generated C# compilation fails without a mapped template source error.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        public RenderDelegate<TData> CompileFile<TData>(string path) where TData : notnull
        {
            SourceDocument document = new(path, Path.GetFullPath(path));
            using TextReader reader = _sourceFactory?.Invoke(document) ?? File.OpenText(document.FilePath);
            return Compile<TData>(reader, document);
        }
    }
}
