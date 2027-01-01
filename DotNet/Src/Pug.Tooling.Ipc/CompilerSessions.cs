/********************************************************************************
* CompilerSessions.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;

using Binder = Microsoft.CSharp.RuntimeBinder.Binder;

namespace Pug.Tooling.Ipc
{
    using Common;
    using Compilation;

    /// <summary>Owns the compilers and compiled JSON renderers for one client connection.</summary>
    internal sealed class CompilerSessions : IDisposable
    {
        #region Private
        private static long s_nextHandle;

        private readonly ConcurrentDictionary<long, object> _handles = new();

        private sealed record Session(TemplateCompiler Compiler, string WorkingDirectory, RenderOptions RenderOptions);

        private sealed record CompiledTemplate(string WorkingDirectory, RenderOptions RenderOptions, AsyncRenderDelegate<JsonModel> Render);

        /// <summary>Loads each generated template into its own collectible context, sharing Pug with the host.</summary>
        private sealed class TemplateAssemblyLoader : IAssemblyLoader
        {
            public Assembly Resolve(Assembly contextAssembly, AssemblyName assemblyName) => AssemblyLoadContext
                .GetLoadContext(contextAssembly)!
                .LoadFromAssemblyName(assemblyName);

            public Assembly Load(Assembly contextAssembly, Stream assemblyImage)
            {
                // The optional name is for diagnostics. Each context has its own assembly cache and unloads independently.
                AssemblyLoadContext context = new(null, isCollectible: true);

                // The shared C# binder can cache the generated calling type after dynamic access such as JsonData.name.
                // Preload a private copy now because release can start unloading before the first render needs it.
                context.LoadFromAssemblyPath(typeof(Binder).Assembly.Location);

                assemblyImage.Position = 0;
                return context.LoadFromStream(assemblyImage);
            }
        }

        private static void Unload(object value)
        {
            if (value is CompiledTemplate compilation)
                AssemblyLoadContext
                    .GetLoadContext(compilation.Render.Method.Module.Assembly)!
                    .Unload();
        }

        private long AddHandle(object value)
        {
            long handle = Interlocked.Increment(ref s_nextHandle);
            _handles[handle] = value;
            return handle;
        }

        private T GetHandle<T>(long handle) where T : class => _handles.TryGetValue(handle, out object? value) && value is T entry
            ? entry
            : throw new UnknownHandleException();
        #endregion

        /// <summary>Creates a compiler and loads its render filters once, using its own working directory.</summary>
        public CreateCompilerResult Create(CreateCompilerParams parameters, CancellationToken cancellationToken = default)
        {
            CompilationOptions options;
            try
            {
                options = CompilationOptions.Default with
                {
                    LanguageVersion = parameters.LanguageVersion,
                    AssemblyLoader = new TemplateAssemblyLoader()
                };
            }
            catch (ArgumentException error)
            {
                throw new InvalidRpcParameterException(nameof(parameters.LanguageVersion), error);
            }

            // Without filter providers, nothing else checks cancellation before the session gets a handle.
            cancellationToken.ThrowIfCancellationRequested();

            RenderOptions renderOptions = RenderOptions.Default;
            if (parameters.FilterProviders.Length > 0)
                try
                {
                    renderOptions = renderOptions with
                    {
                        Filters = FilterProviders.Load
                        (
                            parameters.FilterProviders,
                            FilterProviders.DefaultAssemblyLoader,
                            path => Path.GetFullPath(path, parameters.WorkingDirectory),
                            cancellationToken
                        )
                    };
                }
                catch (Exception error) when (error is IOException or ArgumentException or TypeLoadException or BadImageFormatException or InvalidOperationException or UnauthorizedAccessException)
                {
                    throw new InvalidRpcParameterException(nameof(parameters.FilterProviders), error);
                }

            Session session = new
            (
                new TemplateCompiler(options),
                parameters.WorkingDirectory,
                renderOptions
            );
            return new CreateCompilerResult
            (
                AddHandle(session)
            );
        }

        /// <summary>Compiles an entry and retains its renderer when compilation succeeds.</summary>
        public CompileFileResult CompileFile(CompileFileParams parameters, CancellationToken cancellationToken)
        {
            Session session = GetHandle<Session>(parameters.Handle);

            // Opening the entry separately distinguishes source-access diagnostics from assembly-loader failures.
            string? path = null;
            SourceDocument document;
            TextReader reader;
            try
            {
                path = Path.GetFullPath(parameters.Path, session.WorkingDirectory);
                document = new SourceDocument(parameters.Path, path);
                // Checking between path validation and I/O preserves the diagnostic for an invalid path.
                cancellationToken.ThrowIfCancellationRequested();

                reader = session.Compiler.Options.SourceFactory(document);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return new CompileFileResult
                (
                    null,
                    [
                        new Diagnostic
                        (
                            DiagnosticCode.SourceResolutionFailed.ToCode(),
                            error.Message,
                            DiagnosticSeverity.Error,
                            new SourceLocation(1, 1),
                            new SourceDocument(parameters.Path, path)
                        )
                    ]
                );
            }

            CompilationResult<JsonModel> result;
            using (reader)
                result = session.Compiler.Compile<JsonModel>(reader, document, cancellationToken);

            long? handle = null;
            if (result.RenderDelegate is { } render)
                handle = AddHandle
                (
                    new CompiledTemplate(session.WorkingDirectory, session.RenderOptions, render)
                );

            return new CompileFileResult(handle, result.Diagnostics);
        }

        /// <summary>Uses the retained renderer to produce HTML in memory or write it to the caller's destination.</summary>
        public async Task<RenderResult> RenderAsync(RenderParams parameters, CancellationToken cancellationToken)
        {
            CompiledTemplate compilation = GetHandle<CompiledTemplate>(parameters.Handle);

            // Report unknown handles first. Model conversion serializes and reparses the entire input.
            cancellationToken.ThrowIfCancellationRequested();

            JsonModel model;
            try
            {
                model = new JsonModel
                (
                    parameters.Data.ToJsonString()
                );
            }
            catch (Exception error) when (error is ArgumentException or OverflowException)
            {
                throw new InvalidRpcParameterException(nameof(parameters.Data), error);
            }

            RenderOptions options = compilation.RenderOptions with { PrettyPrint = parameters.PrettyPrint };
            if (parameters.OutputPath is null)
                return new RenderResult
                (
                    await compilation.Render.RenderStringAsync(model, options, cancellationToken)
                );

            string destination;
            try
            {
                destination = Path.GetFullPath(parameters.OutputPath, compilation.WorkingDirectory);
            }
            catch (Exception error) when (error is ArgumentException or NotSupportedException)
            {
                throw new InvalidRpcParameterException(nameof(parameters.OutputPath), error);
            }

            await FileRenderer.RenderFileAsync(compilation.Render, model, destination, options, FileRenderer.WriteFileAsync, cancellationToken);
            return new RenderResult(null, destination);
        }

        /// <summary>Releases a single handle. Operations that already acquired its value can finish.</summary>
        public void ReleaseHandle(HandleParams parameters)
        {
            if (!_handles.TryRemove(parameters.Handle, out object? value))
                throw new UnknownHandleException();

            Unload(value);
        }

        /// <summary>Releases the remaining handles after the connection has finished dispatching requests.</summary>
        public void Dispose()
        {
            foreach (object value in _handles.Values)
                Unload(value);

            _handles.Clear();
        }
    }
}
