/********************************************************************************
* CompilationOptions.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Reflection;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Compilation
{
    using CodeAnalysis;
    using Properties;
    using CSharpLanguageVersion = LanguageVersion;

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
        /// Creates a new <see cref="CompilationOptions"/> instance.
        /// </summary>
        public CompilationOptions()
        {
            // A property initializer bypasses the init accessor, so it would not
            // initialize ParsedLanguageVersion.
            LanguageVersion = "latest";
        }

        /// <summary>
        /// Gets the effective language version used to parse, lower, and compile templates.
        /// </summary>
        internal CSharpLanguageVersion ParsedLanguageVersion { get; private init; }

        /// <summary>
        /// Gets the C# language version used to parse and compile templates.
        /// </summary>
        /// <remarks>
        /// The default is <c>latest</c>. Accepts version numbers such as <c>9</c> or <c>9.0</c>
        /// and the case-insensitive names <c>default</c>, <c>latest</c>, <c>latestmajor</c>, and <c>preview</c>.
        /// C# 8.0 is the minimum supported version. Later versions depend on the compiler bundled with Pug.
        /// This setting applies to runtime compilation.
        /// </remarks>
        /// <example><code>CompilationOptions options = new() { LanguageVersion = "9.0" };</code></example>
        /// <exception cref="ArgumentNullException">The assigned value is null</exception>
        /// <exception cref="ArgumentException">The assigned value is not a recognized C# language version, or selects a version earlier than C# 8.0.</exception>
        public string LanguageVersion
        {
            get;
            init
            {
                if (LanguageVersionFacts.TryParse(value ?? throw new ArgumentNullException(nameof(value)), out CSharpLanguageVersion parsed))
                {
                    CSharpLanguageVersion effective = parsed.MapSpecifiedToEffectiveVersion();

                    if (effective >= CSharpParseOptions.Minimum.LanguageVersion)
                    {
                        field = value;
                        ParsedLanguageVersion = effective;
                        return;
                    }
                }

                throw new ArgumentException
                (
                    string.Format
                    (
                        Resources.Culture,
                        Resources.CompilationOptions_InvalidLanguageVersion,
                        CSharpParseOptions.Minimum.LanguageVersion.ToDisplayString()
                    ),
                    nameof(value)
                );
            }
        }

        /// <summary>
        /// Gets the strategy used to resolve dependencies and load generated assemblies.
        /// </summary>
        /// <remarks>
        /// The default searches the current application domain and loads assemblies using APIs available
        /// in .NET Standard 2.0. Supply a custom implementation when model types are loaded into an isolated
        /// runtime assembly-loading scope. The loader must support concurrent calls.
        /// </remarks>
        public IAssemblyLoader AssemblyLoader { get; init; } = DefaultAssemblyLoader.Instance;

        /// <summary>
        /// Gets the settings that control template expansion and generated C# identifiers.
        /// </summary>
        /// <remarks>A <see cref="TemplateCompiler"/> snapshots these settings when it is constructed.</remarks>
        public CodeGenerationOptions CodeGeneration { get; init; } = CodeGenerationOptions.Default;

        /// <summary>
        /// Gets whether runtime-compiled templates can explicitly access non-public types and members.
        /// </summary>
        /// <remarks>
        /// The default is <see langword="false"/>. This setting applies to compilation and diagnostics queries.
        /// Members must be present in the selected assembly metadata. Bare model variables still come from public
        /// readable instance properties. Source-generated templates follow the consuming project's accessibility rules.
        /// </remarks>
        /// <example><code>CompilationOptions options = new() { IgnoreAccessibility = true };</code></example>
        public bool IgnoreAccessibility { get; init; }

        /// <summary>
        /// Gets additional assemblies available to C# expressions in templates.
        /// </summary>
        /// <remarks>
        /// Framework references, the model assembly, and assemblies required by generated code are
        /// collected automatically. Additional assemblies and their direct dependencies must be loadable
        /// and have physical assembly files. Dynamic assemblies are not supported.
        /// The assigned collection is copied into an immutable snapshot during initialization.
        /// </remarks>
        /// <example><code>CompilationOptions options = new() { References = [typeof(TemplateHelpers).Assembly] };</code></example>
        /// <exception cref="ArgumentNullException">The assigned value is <see langword="null"/>.</exception>
        public IReadOnlyCollection<Assembly> References
        {
            get;
            init => field = value?.ToImmutableList() ?? throw new ArgumentNullException(nameof(value));
        } = [];

        /// <summary>
        /// Gets or sets the factory used to open entry files, includes, and inherited templates.
        /// </summary>
        /// <remarks>
        /// By default, sources are opened from the filesystem. The supplied document has an absolute
        /// <see cref="SourceDocument.FilePath"/>. Relative references resolve against the referring file.
        /// Include and extends paths accept both <c>/</c> and <c>\</c> as directory separators on all platforms.
        /// Pug.NET appends <c>.pug</c> to extensionless references before calling this factory.
        /// For example, <c>include Partials\Header</c> opens <c>Partials/Header.pug</c>.
        /// This also applies to filtered includes. Extension detection follows .NET path rules.
        /// Explicit extensions and entry-file paths are preserved.
        /// Ordinary includes with an extension other than <c>.pug</c> insert literal, unescaped text;
        /// for example, <c>include styles.css</c> preserves the CSS without evaluating Pug interpolation.
        /// The extension check is case-sensitive. Entry files and extends targets are parsed as Pug
        /// regardless of their extension.
        /// The factory must return a fresh reader for each call. The compiler owns and disposes that reader.
        /// Filtered includes also use this factory; their complete text is captured during compilation
        /// and passed literally to the named filter during rendering, regardless of the file extension.
        /// This factory is not called for entry sources passed to <c>Compile</c> or <c>CompileText</c>.
        /// A custom factory must support concurrent calls if the compiler is used concurrently.
        /// Referenced sources, including raw and filtered includes, must remain unchanged for the compiler's lifetime.
        /// The factory must return stable content for each resolved path; create a new compiler when that content changes.
        /// Included fragments and layouts are cached, and cache hits do not invoke the factory.
        /// </remarks>
        public Func<SourceDocument, TextReader> SourceFactory { get; init; } = static document => File.OpenText(document.FilePath);

        /// <summary>
        /// Gets the default runtime compilation settings.
        /// </summary>
        /// <remarks>
        /// The default settings use <see cref="CodeGenerationOptions.Default"/>, the default compiled assembly loader,
        /// use the latest supported C# language version, enforce normal accessibility rules, add no assembly references,
        /// and open template sources from the filesystem.
        /// </remarks>
        public static CompilationOptions Default { get; } = new();
    }

    /// <summary>
    /// Provides helpers for customizing <see cref="CompilationOptions"/> while preserving the original settings.
    /// </summary>
    public static class CompilationOptionsExtensions
    {
        extension(CompilationOptions options)
        {
            /// <summary>
            /// Creates a copy of the compilation options with an additional assembly reference.
            /// </summary>
            /// <param name="reference">The assembly to make available to C# expressions in templates.</param>
            /// <returns>A copy containing the existing references followed by the supplied assembly.</returns>
            /// <example><code>CompilationOptions options = CompilationOptions.Default.WithReference(typeof(TemplateHelpers).Assembly);</code></example>
            /// <exception cref="ArgumentNullException"><paramref name="reference"/> is <see langword="null"/>.</exception>
            public CompilationOptions WithReference(Assembly reference) => options.WithReferences(reference ?? throw new ArgumentNullException(nameof(reference)));

            /// <summary>
            /// Creates a copy of the compilation options with additional assembly references.
            /// </summary>
            /// <param name="references">The assemblies to make available to C# expressions in templates.</param>
            /// <returns>A copy containing the existing references followed by the supplied assemblies.</returns>
            /// <example>
            /// <code>
            /// CompilationOptions options = CompilationOptions.Default.WithReferences
            /// (
            ///     typeof(TemplateHelpers).Assembly,
            ///     typeof(OtherHelpers).Assembly
            /// );
            /// </code>
            /// </example>
            /// <exception cref="ArgumentNullException"><paramref name="references"/> is <see langword="null"/>.</exception>
            public CompilationOptions WithReferences(params IReadOnlyCollection<Assembly> references) => (options ?? throw new ArgumentNullException(nameof(options))) with
            {
                References = [.. options.References, .. references ?? throw new ArgumentNullException(nameof(references))]
            };
        }
    }
}
