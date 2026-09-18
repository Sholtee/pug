/********************************************************************************
* PugSourceGeneratorBenchmarks.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

using BenchmarkDotNet.Attributes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Pug.Perf
{
    using Compilation;
    using SourceGeneration;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class PugSourceGeneratorBenchmarks
    {
        #region Private
        private CSharpCompilation _compilation = null!;

        private GeneratorDriver
            _generatorDriver = null!,
            _warmDriver = null!;

        private BenchmarkAdditionalText
            _file = null!,
            _changedFile = null!;

        private sealed class BenchmarkAdditionalText(string path, string content) : AdditionalText
        {
            private readonly SourceText _text = SourceText.From(content, Encoding.UTF8);

            public override string Path { get; } = path;

            public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
        }

        private sealed class BenchmarkOptions(string projectDirectory) : AnalyzerConfigOptionsProvider
        {
            private readonly AnalyzerConfigOptions _options = new GlobalBenchmarkOptions(projectDirectory);

            public override AnalyzerConfigOptions GlobalOptions => _options;

            public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _options;

            public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _options;
        }

        private sealed class GlobalBenchmarkOptions(string projectDirectory) : AnalyzerConfigOptions
        {
            private readonly IReadOnlyDictionary<string, string> _values = new Dictionary<string, string>
            {
                ["build_property.MSBuildProjectDirectory"] = projectDirectory
            };

            public override IEnumerable<string> Keys => _values.Keys;

            public override bool TryGetValue(string key, out string value) => _values.TryGetValue(key, out value!);
        }

        private sealed class RoslynPipelineBaseline : IIncrementalGenerator
        {
            public void Initialize(IncrementalGeneratorInitializationContext context)
            {
                IncrementalValuesProvider<int> declarations = context.SyntaxProvider.ForAttributeWithMetadataName
                (
                    typeof(PugTemplateAttribute).FullName!,
                    static (node, _) => node is Microsoft.CodeAnalysis.CSharp.Syntax.CompilationUnitSyntax,
                    static (attributeContext, _) => attributeContext.Attributes.Length
                );

                context.RegisterSourceOutput
                (
                    declarations.Collect().Combine(context.AdditionalTextsProvider.Collect()).Combine(context.AnalyzerConfigOptionsProvider),
                    static (_, _) => { }
                );
            }
        }
        #endregion

        [Params("Small.pug", "Medium.pug", "Large.pug")]
        public string Input { get; set; } = null!;

        [GlobalSetup]
        public void Setup()
        {
            using Stream resource = typeof(PugSourceGeneratorBenchmarks).Assembly.GetManifestResourceStream($"Pug.Perf.PugFiles.{Input}")!;
            using StreamReader reader = new(resource);

            string
                source = reader.ReadToEnd(),
                projectDirectory = Path.GetFullPath("."),
                filePath = Path.Combine(projectDirectory, Input);

            _file = new BenchmarkAdditionalText(filePath, source);
            _changedFile = new BenchmarkAdditionalText(filePath, source + Environment.NewLine);

            DependencyCollector dependencies = DependencyCollector.CreateDefault();
            dependencies.AddType(typeof(PugTemplateAttribute));

            _compilation = CSharpCompilation.Create
            (
                "Pug.Perf.Generated",
                [CSharpSyntaxTree.ParseText($"[assembly: Pug.PugTemplate(\"{Input}\", \"Page\")]", path: Path.Combine(projectDirectory, "GeneratorBenchmarks.cs"))],
                dependencies.References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            );

            BenchmarkOptions options = new(projectDirectory);

            _generatorDriver = CSharpGeneratorDriver.Create
            (
                [new PugSourceGenerator().AsSourceGenerator()],
                [_file],
                CSharpParseOptions.Default,
                options
            );

            // RunGenerators returns a new driver with the incremental cache. Keep that result
            // for warm runs; the cold benchmarks discard their results, so _generatorDriver
            // and _baselineDriver remain cold across invocations.
            _warmDriver = _generatorDriver.RunGenerators(_compilation);

            if (_warmDriver.GetRunResult().GeneratedTrees.IsEmpty || _warmDriver.GetRunResult().Diagnostics.Any(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error))
                throw new InvalidOperationException();
        }

        [Benchmark(Baseline = true)]
        public GeneratorDriver InitialGeneration() => _generatorDriver.RunGenerators(_compilation);

        [Benchmark]
        public GeneratorDriver UnchangedRun() => _warmDriver.RunGenerators(_compilation);

        [Benchmark]
        public GeneratorDriver TemplateChange() => _warmDriver.ReplaceAdditionalText(_file, _changedFile).RunGenerators(_compilation);
    }
}
