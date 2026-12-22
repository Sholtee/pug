/********************************************************************************
* TemplateCompiler.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Compilation
{
    using ASTLowerer;
    using Composition;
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
    /// Each successful compilation loads a new assembly.
    /// Diagnostic queries report C# analysis diagnostics. Compilation reports emission diagnostics.
    /// Both include warnings from embedded C# even on success. The two lists can differ.
    /// Stream, text, and file overloads are provided by <see cref="TemplateCompilerExtensions"/>.
    /// Use <see cref="EmptyModel"/> for templates that do not require model data.
    /// Runtime compilation is incompatible with Native AOT and trimming; use source-generated templates instead.
    /// <para>
    /// A <see cref="TemplateCompiler"/> instance is thread-safe. Multiple threads can call
    /// <see cref="Compile{TModel}"/> and <see cref="GetDiagnostics{TModel}"/> concurrently on the same instance.
    /// Use a separate input reader or stream for each concurrent call. Custom <see cref="CompilationOptions.SourceFactory"/>
    /// and <see cref="CompilationOptions.AssemblyLoader"/> implementations must support concurrent calls.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// TemplateCompiler compiler = new(CompilationOptions.Default);
    /// CompilationResult&lt;PageData&gt; page = compiler.CompileFile&lt;PageData&gt;("Views/Page.pug");
    /// if (page.IsSuccess)
    ///     await page.RenderDelegate(new RenderRequest&lt;PageData&gt; { Output = output, Model = data }, RenderOptions.Default);
    ///
    /// CompilationResult&lt;EmptyModel&gt; greeting = compiler.CompileText&lt;EmptyModel&gt;("h1 Hello");
    /// if (greeting.IsSuccess)
    ///     await greeting.RenderDelegate(RenderRequest.Empty with { Output = output }, RenderOptions.Default);
    ///
    /// TemplateDiagnostics diagnostics = compiler.GetDiagnosticsText&lt;PageData&gt;("h1= Title");
    /// foreach (Diagnostic diagnostic in diagnostics.Diagnostics)
    ///     Console.WriteLine(diagnostic.Message);
    /// </code>
    /// </example>
    /// <remarks>
    /// Creates a compiler with a snapshot of the supplied settings.
    /// </remarks>
    /// <param name="options">Compilation settings.</param>
    /// <exception cref="NotSupportedException">Accessibility bypass was requested, but the loaded C# compiler does not support it.</exception>
    [RequiresDynamicCode("Runtime template compilation requires dynamic code generation. Use source-generated templates instead.")]
    [RequiresUnreferencedCode("Runtime template compilation inspects model and assembly metadata that may be removed by trimming. Use source-generated templates instead.")]
    public sealed class TemplateCompiler(CompilationOptions options) : ITemplateCompiler
    {
        #region Private
        private readonly AssemblyReferenceProvider _assemblyReferenceProvider = new(options.AssemblyLoader);

        private readonly CSharpCompilationOptions _compilationOptions = Compiler.CreateOptions(options.IgnoreAccessibility);

        private readonly TemplateCompositionContext _compositionContext = new
        (
            options.SourceFactory,
            new CSharpParseOptions(options.ParsedLanguageVersion),
            options.CodeGeneration.MaxInheritanceExpansionTokens
        );

        private bool TryPrepare<TModel>
        (
            TextReader source,
            SourceDocument? document,
            DiagnosticBag diagnostics,
            [NotNullWhen(true)] out CSharpCompilation? compilation,
            [NotNullWhen(true)] out DependencyCollector? dependencyCollector,
            [NotNullWhen(true)] out string? generatedTypeName,
            CancellationToken cancellationToken
        ) where TModel : notnull
        {
            ComposedTemplate composition = TemplateComposer.Compose
            (
                _compositionContext,
                new CompositionRequest
                (
                    new TemplateReference(document),
                    diagnostics
                )
                {
                    SourceReader = source,
                    CancellationToken = cancellationToken
                }
            );

            compilation = null;
            dependencyCollector = null;
            generatedTypeName = null;

            if (composition.Tokens is null || !Parser.TryParse(composition, diagnostics, out Document? parsed, cancellationToken))
                return false;

            DependencyCollector dependencies = new(_assemblyReferenceProvider);

            foreach (Assembly reference in Options.References)
                dependencies.AddAssembly(reference);

            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                typeof(TModel),
                document?.Name,
                dependencies,
                requiresSerializableOutput: false,
                Options.CodeGeneration,
                Options.IgnoreAccessibility,
                Options.ParsedLanguageVersion
            );

            if (!DocumentLowerer.Default.TryLower(parsed, request, diagnostics, dependencies, out CompilationUnitSyntax? unit, cancellationToken))
                return false;

            dependencyCollector = dependencies;

            compilation = Compiler.CreateCompilation
            (
                unit,
                $"Pug.Generated.{Guid.NewGuid():N}",
                dependencyCollector.MetadataReferences,
                _compositionContext.ParseOptions,
                _compilationOptions
            );

            generatedTypeName = $"{DocumentLowerer.Namespace.Name}.{request.GeneratedTypeName}";
            return true;
        }
        #endregion

        /// <summary>
        /// Gets the compilation settings supplied to this compiler.
        /// </summary>
        public CompilationOptions Options { get; } = options;

        /// <summary>
        /// Compiles a template reader into a strongly typed renderer.
        /// </summary>
        /// <typeparam name="TModel">The model type. Normal accessibility rules apply unless <see cref="CompilationOptions.IgnoreAccessibility"/> is enabled.</typeparam>
        /// <param name="source">The template reader, read from its current position and left open.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel the operation.</param>
        /// <returns>Compilation diagnostics and a reusable renderer on success; the renderer is null on failure.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public CompilationResult<TModel> Compile<TModel>(TextReader source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));

            DiagnosticBag diagnostics = [];

            if
            (
                !TryPrepare<TModel>
                (
                    source,
                    document,
                    diagnostics,
                    out CSharpCompilation? compilation,
                    out DependencyCollector? dependencyCollector,
                    out string? generatedTypeName,
                    cancellationToken
                )
            )
                return new CompilationResult<TModel>(diagnostics, null, document);

            if (Options.IgnoreAccessibility)
                compilation = AccessCheckAttributes.AddTo(compilation, dependencyCollector.AssemblyNames, _compositionContext.ParseOptions);

            Assembly assembly;

            using (MemoryStream image = new())
            {
                if (!Compiler.TryEmit(compilation, image, diagnostics, cancellationToken))
                    return new CompilationResult<TModel>(diagnostics, null, document);

                assembly = Options.AssemblyLoader.Load
                (
                    typeof(TModel).Assembly,
                    image
                );
            }

            return new CompilationResult<TModel>
            (
                diagnostics,
                (AsyncRenderDelegate<TModel>) Delegate.CreateDelegate
                (
                    typeof(AsyncRenderDelegate<TModel>),
                    assembly.GetType(generatedTypeName, throwOnError: true),
                    DocumentLowerer.RenderMethodName.Text,
                    ignoreCase: false,
                    throwOnBindFailure: true
                ),
                document
            );
        }

        /// <summary>
        /// Checks a template reader, including C# binding, without emitting or loading a template assembly.
        /// </summary>
        /// <typeparam name="TModel">The model type. Normal accessibility rules apply unless <see cref="CompilationOptions.IgnoreAccessibility"/> is enabled.</typeparam>
        /// <param name="source">The template reader, read from its current position and left open.</param>
        /// <param name="document">The source identity. Supply a file path to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel the operation.</param>
        /// <returns>Diagnostics from template checking and C# analysis. Emit-only diagnostics are excluded.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">An assembly reference is unsupported.</exception>
        /// <exception cref="IOException">The source or an assembly reference cannot be read.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        public TemplateDiagnostics GetDiagnostics<TModel>(TextReader source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull
        {
            if (source is null)
                throw new ArgumentNullException(nameof(source));

            DiagnosticBag diagnostics = [];

            if
            (
                TryPrepare<TModel>
                (
                    source,
                    document,
                    diagnostics,
                    out CSharpCompilation? compilation,
                    out _,
                    out _,
                    cancellationToken
                )
            )
                Compiler.GetDiagnostics(compilation, diagnostics, cancellationToken);

            return new TemplateDiagnostics(diagnostics, document, typeof(TModel));
        }
    }
}
