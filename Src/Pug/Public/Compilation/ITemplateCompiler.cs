/********************************************************************************
* ITemplateCompiler.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Threading;

namespace Pug.Compilation
{
    /// <summary>
    /// Compiles and checks templates supplied as readers.
    /// </summary>
    /// <remarks>
    /// Consumers such as batch renderers can accept a compiler so their tests can control
    /// compilation results and cancellation without compiling a template.
    /// </remarks>
    /// <example>
    /// <code>
    /// ITemplateCompiler compiler = new TemplateCompiler(CompilationOptions.Default);
    /// CompilationResult&lt;EmptyModel&gt; page = compiler.CompileFile&lt;EmptyModel&gt;("Page.pug");
    /// </code>
    /// </example>
    public interface ITemplateCompiler
    {
        /// <summary>
        /// Gets the compilation settings. File overloads open templates through the configured source factory.
        /// </summary>
        CompilationOptions Options { get; }

        /// <summary>
        /// Compiles the template into a reusable renderer for <typeparamref name="TModel"/>.
        /// </summary>
        /// <param name="source">The template reader, read from its current position and left open.</param>
        /// <param name="document">The source identity used to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel compilation.</param>
        /// <returns>Compilation diagnostics and a renderer on success.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        CompilationResult<TModel> Compile<TModel>(TextReader source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull;

        /// <summary>
        /// Checks the template for <typeparamref name="TModel"/> without emitting a renderer.
        /// </summary>
        /// <param name="source">The template reader, read from its current position and left open.</param>
        /// <param name="document">The source identity used to resolve relative includes and inheritance.</param>
        /// <param name="cancellationToken">A token that can cancel checking.</param>
        /// <returns>The diagnostics produced while checking the template.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled.</exception>
        TemplateDiagnostics GetDiagnostics<TModel>(TextReader source, SourceDocument? document = null, CancellationToken cancellationToken = default) where TModel : notnull;
    }
}
