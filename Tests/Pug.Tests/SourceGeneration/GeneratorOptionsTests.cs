/********************************************************************************
* GeneratorOptionsTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class GeneratorOptionsTests : SourceGenerationTestsBase
    {
        private sealed class TestAnalyzerConfigOptions(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
        {
            public override IEnumerable<string> Keys => values.Keys;

            public override bool TryGetValue(string key, out string value) => values.TryGetValue(key, out value!);
        }

        private static GeneratorOptions Read(string? projectDirectory, string? prefix = null)
        {
            Dictionary<string, string> values = [];
            if (projectDirectory is not null)
                values["build_property.MSBuildProjectDirectory"] = projectDirectory;
            if (prefix is not null)
                values["build_property.PugInternalVariableNamePrefix"] = prefix;

            return GeneratorOptions.FromAnalyzerConfigOptions(new TestAnalyzerConfigOptions(values));
        }

        [SuppressMessage("Usage", "CA2208:Instantiate argument exceptions correctly", Justification = "Reproduces the message emitted by an init accessor whose implicit parameter is named 'value'.")]
        private static string GetArgumentExceptionMessage(string message) => new ArgumentException(message, "value").Message;

        [Test]
        public static void FromAnalyzerConfigOptions_ValidPropertiesShouldBeUsed()
        {
            string projectDirectory = Path.Combine(Path.GetTempPath(), "PugTests");

            GeneratorOptions options = Read(projectDirectory, "_custom_");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(options.IsValid, Is.True);
                    Assert.That(options.ProjectDirectory, Is.EqualTo(projectDirectory));
                    Assert.That(options.InternalVariableNamePrefix, Is.EqualTo("_custom_"));
                    Assert.That(options.Diagnostics, Is.Null);
                }
            );
        }

        [Test]
        public static void FromAnalyzerConfigOptions_EmptyPrefixShouldUseDefault()
        {
            GeneratorOptions options = Read(Path.GetTempPath(), string.Empty);

            Assert.That(options.InternalVariableNamePrefix, Is.EqualTo(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
        }

        [Test]
        public static void FromAnalyzerConfigOptions_MissingPrefixShouldUseDefault()
        {
            GeneratorOptions options = Read(Path.GetTempPath());

            Assert.That(options.InternalVariableNamePrefix, Is.EqualTo(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("relative/path")]
        public static void FromAnalyzerConfigOptions_InvalidProjectDirectoryShouldReturnDiagnostic(string? projectDirectory)
        {
            GeneratorOptions options = Read(projectDirectory);

            AssertDiagnostic
            (
                options,
                "PUG004",
                GetArgumentExceptionMessage(Resources.SourceGenerator_InvalidProjectDirectory),
                Location.None
            );
        }

        [Test]
        public static void FromAnalyzerConfigOptions_InvalidPrefixShouldReturnDiagnostic()
        {
            GeneratorOptions options = Read(Path.GetTempPath(), "invalid-");

            AssertDiagnostic
            (
                options,
                "PUG004",
                GetArgumentExceptionMessage(Resources.CodeGenerationOptions_InvalidInternalVariableNamePrefix),
                Location.None
            );
        }
    }
}
