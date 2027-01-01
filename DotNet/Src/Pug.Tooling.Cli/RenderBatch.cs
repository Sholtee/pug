/********************************************************************************
* RenderBatch.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.CommandLine.Parsing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Pug.Tooling.Cli
{
    using Common;
    using Compilation;
    using Properties;

    /// <summary>Plans destinations in argument order before opening any output, then renders each job.</summary>
    internal sealed class RenderBatch(string output, TextWriter stdOut, Func<string, byte[], int, Task> flushOutput, bool animateProgress)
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

        private sealed record Job(string Template, string OutputDirectory, string? Name, ModelSource? Model);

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

            await FileRenderer.RenderFileAsync(render, model, destination, options, flushOutput, cancellationToken);

            s.Success = true;
        }

        private async Task<string?> Compile<T>(ITemplateCompiler compiler, Dictionary<string, CompilationResult<T>> cache, string path, CancellationToken cancellationToken) where T : notnull
        {
            if (cache.TryGetValue(path, out CompilationResult<T>? result))
                return result.OutputExtension;

            await using (Spinner s = new($"Compiling '{path}'", stdOut, animateProgress))
            {
                result = compiler.CompileFile<T>(path, cancellationToken);
                s.Success = result.IsSuccess;
            }

            if (result.Diagnostics.Count > 0)
            {
                string entryPath = GetDocumentPath(result.EntryDocument, path);

                foreach (Diagnostic diagnostic in result.Diagnostics)
                {
                    string
                        sourcePath = GetDocumentPath(diagnostic.Document, entryPath),
                        position = diagnostic.Location is { } location ? $"({location.Line},{location.Column})" : string.Empty;

                    await stdOut.WriteLineAsync($"    - {sourcePath}{position}: {diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}", CancellationToken.None);
                }

                static string GetDocumentPath(SourceDocument? document, string @default) => document?.FilePath ?? document?.Name ?? @default;
            }

            if (result.RenderDelegate is null)
                InvalidOperationException.Throw(Resources.CompilationFailed);

            cache.Add(path, result);
            return result.OutputExtension;
        }
        #endregion

        public static RenderBatch Plan
        (
            IReadOnlyList<Token> tokens,
            string root,
            string output,
            TextWriter stdOut,
            Func<string, byte[], int, Task> flushOutput,
            bool animateProgress = false
        )
        {
            root = Path.GetFullPath(root);
            output = Path.TrimEndingDirectorySeparator
            (
                Path.GetFullPath(output)
            );

            RenderBatch batch = new(output, stdOut, flushOutput, animateProgress);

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
            return batch;

            void FinishRender()
            {
                if (template is null)
                    return;

                string relative = Path.GetRelativePath(root, template);
                if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                    InvalidOperationException.Throw(Resources.OutsideRoot, template, root);

                if
                (
                    name is not null &&
                    (
                        string.IsNullOrWhiteSpace(name) ||
                        name.AsSpan().ContainsAny('/', '\\', ':') ||
                        name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        name[^1] is '.' or ' '
                    )
                )
                    InvalidOperationException.Throw(Resources.InvalidName, name);

                string outputDirectory = Path.Combine
                (
                    output,
                    Path.GetDirectoryName(relative) ?? ""
                );

                batch._jobs.Add
                (
                    new Job(template, outputDirectory, name, model)
                );

                name = null;
                model = null;
            }
        }

        public async Task RenderAsync(ITemplateCompiler compiler, RenderOptions options, CancellationToken cancellationToken)
        {
            Dictionary<string, CompilationResult<EmptyModel>> empty = new(InputPathComparer.Instance);
            Dictionary<string, CompilationResult<JsonModel>> json = new(InputPathComparer.Instance);

            // A case-insensitive volume can be mounted on any host. Keep batch outputs portable.
            OrderedDictionary<string, Job> destinations = new(_jobs.Count, StringComparer.OrdinalIgnoreCase);
            List<string> errors = [];

            // Compile first so collision checks use the inferred extensions.
            foreach (Job job in _jobs)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    string? extension = job.Model is null
                        ? await Compile(compiler, empty, job.Template, cancellationToken)
                        : await Compile(compiler, json, job.Template, cancellationToken);

                    string
                        fileName = Path.HasExtension(job.Name)
                            ? job.Name
                            : (job.Name ?? Path.GetFileNameWithoutExtension(job.Template)) + (extension ?? ".html"),
                        destination = Path.Combine(job.OutputDirectory, fileName);

                    if (!destinations.TryAdd(destination, job))
                        ReportConflict(Resources.OutputCollision, destination);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    InvalidOperationException.Throw("{0}: {1}", job.Template, error.Message);
                }
            }

            // A job with a duplicate destination can still have its template overwritten.
            HashSet<string> checkedDirectories = new(destinations.Comparer) { output };
            foreach (Job job in _jobs)
            {
                if (destinations.ContainsKey(job.Template))
                    ReportConflict(Resources.TemplateOutputCollision, job.Template);

                for (string? parent = job.OutputDirectory; parent is not null && checkedDirectories.Add(parent); parent = Path.GetDirectoryName(parent))
                    if (destinations.ContainsKey(parent))
                        ReportConflict(Resources.OutputCollision, parent);
            }

            if (errors.Count > 0)
                InvalidOperationException.Throw
                (
                    string.Join
                    (
                        Environment.NewLine,
                        // Collision order relies on .NET 11's Distinct yielding each message at its first occurrence.
                        // https://github.com/dotnet/runtime/blob/v11.0.1/src/libraries/System.Linq/src/System/Linq/Distinct.cs#L111-L142
                        errors.Distinct(destinations.Comparer)
                    )
                );

            // Render in argument order only after every destination passes validation.
            foreach ((string destination, Job job) in destinations)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    if (job.Model is { } model)
                    {
                        await WriteAsync
                        (
                            json[job.Template].RenderDelegate!,
                            model.Read(),
                            destination,
                            options,
                            cancellationToken
                        );
                    }
                    else
                        await WriteAsync(empty[job.Template].RenderDelegate!, EmptyModel.Instance, destination, options, cancellationToken);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    // The CLI prints only the exception message, so include the template path to identify the failed job.
                    InvalidOperationException.Throw("{0}: {1}", job.Template, error.Message);
                }
            }

            void ReportConflict(string format, string path) => errors.Add
            (
                string.Format(Resources.Culture, format, path)
            );
        }
    }
}
