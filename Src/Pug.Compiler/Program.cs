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
using System.Threading.Tasks;

namespace Pug.Compiler
{
    using Compilation;
    using Properties;

    /// <summary>Declares the pugc command and runs one ordered render batch per invocation.</summary>
    internal static class Program
    {
        [DoesNotReturn]
        public static void Error(string format, params object[] arguments) => throw new InvalidOperationException
        (
            string.Format(Resources.Culture, format, arguments)
        );

        public static Task<int> Main(string[] args)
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
                async (result, cancellationToken) =>
                {
                    try
                    {
                        RenderBatch batch = RenderBatch.Plan
                        (
                            result.Tokens,
                            result.GetValue(root) ?? Directory.GetCurrentDirectory(),
                            result.GetRequiredValue(output)
                        );

                        await batch
                            .RenderAsync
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
                                    )
                                ),
                                RenderOptions.Default with
                                {
                                    PrettyPrint = result.GetValue(prettify),
                                    Filters = FilterProviders.Load
                                    (
                                        result.GetValue(providers) ?? [],
                                        cancellationToken
                                    )
                                },
                                cancellationToken
                            )
                            .ConfigureAwait(false);

                        return 0;
                    }
                    catch (Exception error) when (error is not OperationCanceledException)
                    {
                        await Console
                            .Error
                            .WriteAsync(error.Message)
                            .ConfigureAwait(false);

                        return -1;
                    }
                }
            );

            return command.Parse(args).InvokeAsync();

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
