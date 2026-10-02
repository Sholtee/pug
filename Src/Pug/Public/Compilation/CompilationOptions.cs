/********************************************************************************
* CompilationOptions.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Immutable;
using System.IO;
using System.Reflection;

namespace Pug.Compilation
{
    /// <summary>
    /// Configures runtime template compilation.
    /// </summary>
    /// <remarks>
    /// A <see cref="TemplateCompiler"/> snapshots these settings when it is constructed.
    /// Model data and filters belong to the options supplied when rendering.
    /// </remarks>
    /// <example>
    /// <code>
    /// CompilationOptions options = new()
    /// {
    ///     References = [typeof(TemplateHelpers).Assembly]
    /// };
    /// TemplateCompiler compiler = new(options);
    /// </code>
    /// </example>
    public sealed record CompilationOptions
    {
        /// <summary>
        /// Gets the strategy used to resolve dependencies and find and load generated assemblies.
        /// </summary>
        /// <remarks>
        /// The default searches the current application domain and loads assemblies using APIs available
        /// in .NET Standard 2.0. Supply a custom implementation when model types are loaded into an isolated
        /// runtime assembly-loading scope. The loader must support concurrent calls.
        /// </remarks>
        public IAssemblyLoader AssemblyLoader { get; init; } = DefaultAssemblyLoader.Instance;

        /// <summary>
        /// Gets the settings that control generated C# identifiers and scaffolding.
        /// </summary>
        /// <remarks>A <see cref="TemplateCompiler"/> snapshots these settings when it is constructed.</remarks>
        public CodeGenerationOptions CodeGeneration { get; init; } = CodeGenerationOptions.Default;

        /// <summary>
        /// Gets additional assemblies available to C# expressions in templates.
        /// </summary>
        /// <remarks>
        /// Framework references, the model assembly, and assemblies required by generated code are
        /// collected automatically. Additional assemblies and their direct dependencies must be loadable
        /// and have physical assembly files. Dynamic assemblies are not supported.
        /// </remarks>
        public ImmutableList<Assembly> References { get; init; } = [];

        /// <summary>
        /// Gets or sets the factory used to open entry files, includes, and inherited templates.
        /// </summary>
        /// <remarks>
        /// By default, sources are opened from the filesystem. The supplied document has an absolute
        /// <see cref="SourceDocument.FilePath"/>; relative references remain resolved against the referring file.
        /// The factory must return a fresh reader for each call. The compiler owns and disposes that reader.
        /// Filtered includes also use this factory; their complete text is captured during compilation
        /// and passed literally to the named filter during rendering, regardless of the file extension.
        /// This factory is not called for entry sources passed to <c>Compile</c> or <c>CompileText</c>.
        /// A custom factory must support concurrent calls if the compiler is used concurrently.
        /// Referenced Pug sources are cached for the compiler's lifetime. The factory must return stable source content
        /// for each resolved path; create a new compiler when that content changes. Cache hits do not invoke the factory.
        /// </remarks>
        public Func<SourceDocument, TextReader> SourceFactory { get; init; } = static document => File.OpenText(document.FilePath);

        /// <summary>
        /// Gets a value indicating whether renderers for named templates are reused across compiler instances.
        /// </summary>
        /// <remarks>
        /// The default is <see langword="false"/>. When enabled, the normalized non-empty
        /// <see cref="SourceDocument.Name"/> and model type identify a generated assembly that is shared
        /// by concurrent compilers targeting the same model assembly. The first successfully loaded
        /// renderer is reused for that identity for the lifetime of the model assembly; later source and compilation
        /// option changes are not observed. Anonymous templates are always compiled independently.
        /// </remarks>
        public bool ReuseNamedRenderers { get; init; }

        /// <summary>
        /// Gets the default runtime compilation settings.
        /// </summary>
        /// <remarks>
        /// The default settings use <see cref="CodeGenerationOptions.Default"/>, the default compiled assembly loader,
        /// add no assembly references, open template sources from the filesystem, and do not resolve named templates.
        /// </remarks>
        public static CompilationOptions Default { get; } = new();
    }
}
