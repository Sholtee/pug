/********************************************************************************
* SourceGenerationTestsBase.cs                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Moq;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.SourceGeneration.Tests
{
    using Properties;

    internal abstract class SourceGenerationTestsBase
    {
        private sealed class TestAnalyzerConfigOptions(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
        {
            public override IEnumerable<string> Keys => values.Keys;

            public override bool TryGetValue(string key, out string value) => values.TryGetValue(key, out value!);
        }

        protected sealed class MemoryAdditionalText(string path, string? content) : AdditionalText
        {
            private readonly SourceText? _text = content is null ? null : SourceText.From(content, Encoding.UTF8);

            public override string Path { get; } = path;

            public override SourceText? GetText(CancellationToken cancellationToken = default) => _text;
        }

        protected sealed class CollectingGenerator<T>(Func<IncrementalGeneratorInitializationContext, IncrementalValuesProvider<T>> createProvider) : IIncrementalGenerator
        {
            public List<T> Results { get; } = [];

            public void Initialize(IncrementalGeneratorInitializationContext context) =>
                context.RegisterSourceOutput(createProvider(context), (_, value) => Results.Add(value));
        }

        protected static AnalyzerConfigOptions CreateAnalyzerConfigOptions(string? projectDirectory, string? prefix = null, string? maxExpansionTokens = null)
        {
            Dictionary<string, string> values = [];

            if (projectDirectory is not null)
                values["build_property.MSBuildProjectDirectory"] = projectDirectory;
            if (prefix is not null)
                values["build_property.PugInternalVariableNamePrefix"] = prefix;
            if (maxExpansionTokens is not null)
                values["build_property.PugMaxInheritanceExpansionTokens"] = maxExpansionTokens;

            return new TestAnalyzerConfigOptions(values);
        }

        protected static AnalyzerConfigOptionsProvider CreateAnalyzerConfigOptionsProvider(AnalyzerConfigOptions options)
        {
            Mock<AnalyzerConfigOptionsProvider> provider = new(MockBehavior.Strict);
            provider.Setup(value => value.GlobalOptions).Returns(options);
            return provider.Object;
        }

        protected static CSharpGeneratorDriver CreateDriver(IIncrementalGenerator generator, IEnumerable<AdditionalText>? files = null, AnalyzerConfigOptions? options = null, bool trackIncrementalGeneratorSteps = false) => CSharpGeneratorDriver.Create
        (
            [generator.AsSourceGenerator()],
            additionalTexts: files,
            optionsProvider: options is null ? null : CreateAnalyzerConfigOptionsProvider(options),
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps)
        );

        protected static RoslynDiagnostic AssertDiagnostic(RoslynDiagnostic diagnostic, string id, string message)
        {
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Id, Is.EqualTo(id));
                    Assert.That(diagnostic.GetMessage(Resources.Culture), Is.EqualTo(message));
                }
            );

            return diagnostic;
        }

        protected static RoslynDiagnostic AssertDiagnostic(IHasDiagnostics value, string id, string message)
        {
            RoslynDiagnostic diagnostic = value.Diagnostics!.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value.IsValid, Is.False);
                    AssertDiagnostic(diagnostic, id, message);
                }
            );

            return diagnostic;
        }

        protected static RoslynDiagnostic AssertDiagnostic(IHasDiagnostics value, string id, string message, Location expectedLocation)
        {
            RoslynDiagnostic diagnostic = AssertDiagnostic(value, id, message);

            Assert.That(diagnostic.Location, Is.EqualTo(expectedLocation));

            return diagnostic;
        }
    }
}
