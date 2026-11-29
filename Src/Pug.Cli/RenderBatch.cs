/********************************************************************************
* RenderBatch.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.CommandLine.Parsing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Pug.Cli
{
    using Compilation;
    using Properties;

    /// <summary>Plans destinations in argument order before opening any output, then renders each job.</summary>
    internal sealed class RenderBatch(TextWriter stdOut, Action<string, ReadOnlySpan<byte>> flushOutput, bool animateProgress)
    {
        #region Private
        private readonly record struct ModelSource(string Value, bool IsFile)
        {
            public JsonModel Read()
            {
                if (!IsFile)
                    return new JsonModel(Value);

                using FileStream input = File.OpenRead(Value);
                return new JsonModel(input);
            }
        }

        private sealed record Job(string Template, string Destination, ModelSource? Model);

        private readonly List<Job> _jobs = [];

        private async Task WriteAsync<T>
        (
            AsyncRenderDelegate<T> render,
            T model,
            string destination,
            RenderOptions options,
            CancellationToken cancellationToken
        ) where T : notnull
        {
            await using Spinner s = new($"Rendering '{destination}'", stdOut, animateProgress);

            // A template failure must leave any existing output intact.
            using MemoryStream output = new();

            await render
            (
                new RenderRequest<T>
                {
                    Model = model,
                    Output = output,
                    CancellationToken = cancellationToken
                },
                options
            );

            flushOutput
            (
                destination,
                output
                    .GetBuffer()
                    .AsSpan(0, (int) output.Length)
            );

            s.Success = true;
        }

        private async Task<AsyncRenderDelegate<T>> Compile<T>(ITemplateCompiler compiler, Dictionary<string, AsyncRenderDelegate<T>> cache, string path, CancellationToken cancellationToken) where T : notnull
        {
            if (cache.TryGetValue(path, out AsyncRenderDelegate<T>? render))
                return render;

            CompilationResult<T> result;

            await using (Spinner s = new($"Compiling '{path}'", stdOut, animateProgress))
            {
                result = compiler.CompileFile<T>(path, cancellationToken);
                s.Success = result.IsSuccess;
            }

            if (result.Diagnostics.Count > 0)
            {
                string entryPath = result.EntryDocument?.FilePath ?? result.EntryDocument?.Name ?? path;

                foreach (Diagnostic diagnostic in result.Diagnostics)
                {
                    string
                        sourcePath = diagnostic.Document?.FilePath ?? diagnostic.Document?.Name ?? entryPath,
                        position = diagnostic.Location is { } location ? $"({location.Line},{location.Column})" : string.Empty;

                    await stdOut.WriteLineAsync($"    - {sourcePath}{position}: {diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
                }
            }

            if (result.RenderDelegate is null)
                InvalidOperationException.Throw(Resources.CompilationFailed);

            cache.Add(path, result.RenderDelegate);
            return result.RenderDelegate;
        }

        /// <summary>Checks output ancestors for collisions and links before rendering starts.</summary>
        private void ValidateOutputDirectories(string output, HashSet<string> destinations)
        {
            // Validate against the complete destination set so file/directory conflicts are
            // independent of render order. Inspect each distinct directory spelling once.
            HashSet<string> checkedDirectories = new(StringComparer.Ordinal) { output };
            foreach (Job job in _jobs)
            {
                for (string? parent = Path.GetDirectoryName(job.Destination); parent is not null && checkedDirectories.Add(parent); parent = Path.GetDirectoryName(parent))
                {
                    if (destinations.Contains(parent))
                        InvalidOperationException.Throw(Resources.OutputCollision, parent);

                    if (new DirectoryInfo(parent).LinkTarget is not null)
                        InvalidOperationException.Throw(Resources.LinkedOutputDirectory, parent);
                }
            }
        }

        private void AddJob(Job job) => _jobs.Add(job);
        #endregion

        public static Action<string, ReadOnlySpan<byte>> DefaultOutputWriter { get; } = static (destination, output) =>
        {
            Directory.CreateDirectory
            (
                Path.GetDirectoryName(destination)!
            );
            File.WriteAllBytes(destination, output);
        };

        public static RenderBatch Plan
        (
            IReadOnlyList<Token> tokens,
            string root,
            string output,
            TextWriter stdOut,
            Action<string, ReadOnlySpan<byte>> flushOutput,
            bool animateProgress = false
        )
        {
            root = Path.GetFullPath(root);
            output = Path.TrimEndingDirectorySeparator
            (
                Path.GetFullPath(output)
            );

            RenderBatch batch = new(stdOut, flushOutput, animateProgress);

            // A case-insensitive volume can be mounted on any host. Keep batch outputs portable.
            HashSet<string> destinations = new(StringComparer.OrdinalIgnoreCase);

            string?
                template = null,
                name = null;

            ModelSource? model = null;

            // System.CommandLine has already tokenized and validated the options. Its per-option
            // arrays lose the interleaving that binds a name or a model to its template.
            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i] is not { Type: TokenType.Option, Value: not "--prettify" } option)
                    continue;

                if (++i == tokens.Count || tokens[i].Type != TokenType.Argument)
                    InvalidOperationException.Throw(Resources.MissingValue, option.Value);

                string value = tokens[i].Value;
                switch (option.Value)
                {
                    case "--template":
                        FinishRender();
                        template = Path.GetFullPath(value);
                        break;

                    case "--name" or "--model-json" or "--model-file" when template is null:
                        InvalidOperationException.Throw(Resources.RequiresTemplate, option.Value);
                        break;

                    case "--name":
                        if (name is not null)
                            InvalidOperationException.Throw(Resources.DuplicateName);

                        name = value;
                        break;

                    case "--model-json" or "--model-file":
                        if (model is not null)
                            FinishRender();
                        else if (name is not null)
                            InvalidOperationException.Throw(Resources.ModelAfterName);

                        model = new ModelSource(value, IsFile: option.Value == "--model-file");
                        break;
                }
            }
            FinishRender();
            batch.ValidateOutputDirectories(output, destinations);
            return batch;

            void FinishRender()
            {
                if (template is null)
                    return;

                string relative = Path.GetRelativePath(root, template);
                if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                    InvalidOperationException.Throw(Resources.OutsideRoot, template, root);

                if (name is null)
                    name = Path.ChangeExtension
                    (
                        Path.GetFileName(template),
                        ".html"
                    );
                else if
                (
                    string.IsNullOrWhiteSpace(name) ||
                    name.AsSpan().ContainsAny('/', '\\', ':') ||
                    name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    name.EndsWith('.') || name.EndsWith(' ')
                )
                    InvalidOperationException.Throw(Resources.InvalidName, name);
                else if (!Path.HasExtension(name))
                    name += ".html";

                string destination = Path.Combine
                (
                    output,
                    Path.GetDirectoryName(relative) ?? "",
                    name
                );
                if (!destinations.Add(destination))
                    InvalidOperationException.Throw(Resources.OutputCollision, destination);

                batch.AddJob
                (
                    new Job(template, destination, model)
                );

                name = null;
                model = null;
            }
        }

        public async Task RenderAsync(ITemplateCompiler compiler, RenderOptions options, CancellationToken cancellationToken)
        {
            Dictionary<string, AsyncRenderDelegate<EmptyModel>> empty = new(InputPathComparer.Instance);
            Dictionary<string, AsyncRenderDelegate<JsonModel>> json = new(InputPathComparer.Instance);

            foreach (Job job in _jobs)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    Task write = job.Model is { } model
                        ? WriteAsync
                        (
                            await Compile(compiler, json, job.Template, cancellationToken),
                            model.Read(),
                            job.Destination,
                            options,
                            cancellationToken
                        )
                        : WriteAsync
                        (
                            await Compile(compiler, empty, job.Template, cancellationToken),
                            EmptyModel.Instance,
                            job.Destination,
                            options,
                            cancellationToken
                        );

                    await write;
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    // The CLI prints only the exception message, so include the template path to identify the failed job.
                    InvalidOperationException.Throw("{0}: {1}", job.Template, error.Message);
                }
            }
        }
    }
}
