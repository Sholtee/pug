/********************************************************************************
* CompilationOptions.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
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
    /// CompilationOptions options = new();
    /// options.References.Add(typeof(TemplateHelpers).Assembly);
    /// TemplateCompiler compiler = new(options);
    /// </code>
    /// </example>
    public sealed class CompilationOptions
    {
        /// <summary>
        /// Gets additional assemblies available to C# expressions in templates.
        /// </summary>
        /// <remarks>
        /// Framework references, the model assembly, and assemblies required by generated code are
        /// collected automatically. Additional assemblies and their direct dependencies must be loadable
        /// and have physical assembly files. Dynamic assemblies are not supported.
        /// </remarks>
        public ICollection<Assembly> References { get; } = new List<Assembly>();

        /// <summary>
        /// Gets or sets the factory used to open entry files, includes, and inherited templates.
        /// </summary>
        /// <remarks>
        /// When unset, sources are opened from the filesystem. The supplied document has an absolute
        /// <see cref="SourceDocument.FilePath"/>; relative references remain resolved against the referring file.
        /// The factory must return a fresh reader for each call. The compiler owns and disposes that reader.
        /// Filtered includes also use this factory; their complete text is captured during compilation
        /// and passed literally to the named filter during rendering, regardless of the file extension.
        /// This factory is not called for entry sources passed to <c>Compile</c> or <c>CompileText</c>.
        /// A custom factory must support concurrent calls if the compiler is used concurrently.
        /// </remarks>
        public Func<SourceDocument, TextReader>? SourceFactory { get; set; }
    }
}
