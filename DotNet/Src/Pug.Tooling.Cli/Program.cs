/********************************************************************************
* Program.cs                                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.CommandLine;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Pug.Tooling.Cli
{
    using Common;
    using Compilation;
    using Properties;

    /// <summary>Declares the pugc command and runs one ordered render batch per invocation.</summary>
    internal sealed class Program
    (
        Func<string, byte[], int, Task> writeOutput,
        Func<string, Assembly> loadAssembly,
        TextWriter stdOutput,
        TextWriter errorOutput,
        Func<SourceDocument, TextReader> sourceFactory,
        bool animateProgress = false
    )
    {
        [ExcludeFromCodeCoverage]
        public static Task<int> Main(string[] args)
        {
            Console.InputEncoding = Console.OutputEncoding = Encoding.UTF8;

            return new Program
            (
                FileRenderer.WriteFileAsync,
                FilterProviders.DefaultAssemblyLoader,
                Console.Out,
                Console.Error,
                CompilationOptions.Default.SourceFactory,
                animateProgress: !Console.IsOutputRedirected
            )
            .RunAsync(args);
        }

        [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The CLI reports failures from user templates and filter providers on stderr and returns a failure exit code.")]
        public Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
        {
            Option<string>
                root = new("--root") { Description = Resources.Help_Root },
                output = new("--output-directory") { Description = Resources.Help_OutputDirectory, Required = true };

            Option<string[]>
                providers = Repeated("--filter-provider", Resources.Help_FilterProvider),
                references = Repeated("--reference", Resources.Help_Reference);

            Option<bool> prettify = new("--prettify") { Description = Resources.Help_Prettify };

            RootCommand command = new(Resources.Help_Description)
            {
                Repeated("--template", Resources.Help_Template, true),
                Repeated("--model-json", Resources.Help_ModelJson),
                Repeated("--model-file", Resources.Help_ModelFile),
                Repeated("--name", Resources.Help_Name),
                providers,
                references,
                output,
                root,
                prettify
            };

            command.SetAction
            (
                async (result, commandToken) =>
                {
                    try
                    {
                        // The first per-job check comes after directory inspection and assembly loading.
                        commandToken.ThrowIfCancellationRequested();

                        RenderBatch batch = RenderBatch.Plan
                        (
                            result.Tokens,
                            result.GetValue(root) ?? Directory.GetCurrentDirectory(),
                            result.GetRequiredValue(output),
                            stdOutput,
                            writeOutput,
                            animateProgress
                        );

                        await batch.RenderAsync
                        (
                            new TemplateCompiler
                            (
                                CompilationOptions.Default.WithReferences
                                (
                                    Array.ConvertAll
                                    (
                                        result.GetValue(references) ?? [],
                                        Assembly.LoadFrom
                                    )
                                ) with
                                {
                                    SourceFactory = sourceFactory
                                }
                            ),
                            RenderOptions.Default with
                            {
                                PrettyPrint = result.GetValue(prettify),
                                Filters = FilterProviders.Load
                                (
                                    result.GetValue(providers) ?? [],
                                    loadAssembly,
                                    commandToken
                                )
                            },
                            commandToken
                        );

                        return 0;
                    }
                    catch (Exception error)
                    {
                        // Cancellation itself is reported through this writer.
                        await errorOutput.WriteAsync(error.Message, CancellationToken.None);
                        return -1;
                    }
                }
            );

            return command.Parse(args).InvokeAsync
            (
                new InvocationConfiguration
                {
                    Output = stdOutput,
                    Error = errorOutput
                },
                cancellationToken
            );

            static Option<string[]> Repeated(string name, string description, bool required = false) => new(name)
            {
                Description = description,
                // Keep the following option visible to the ordered planner, which requires one value per occurrence.
                Arity = ArgumentArity.ZeroOrMore,
                Required = required
            };
        }
    }
}
