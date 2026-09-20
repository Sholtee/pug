/********************************************************************************
* GeneratorOptionsTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    [TestFixture]
    internal sealed class GeneratorOptionsTests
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

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(options.IsValid, Is.False);
                    Assert.That(options.Diagnostics!.Single().Id, Is.EqualTo("PUG004"));
                }
            );
        }

        [Test]
        public static void FromAnalyzerConfigOptions_InvalidPrefixShouldReturnDiagnostic()
        {
            GeneratorOptions options = Read(Path.GetTempPath(), "invalid-");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(options.IsValid, Is.False);
                    Assert.That(options.Diagnostics!.Single().Id, Is.EqualTo("PUG004"));
                }
            );
        }
    }
}
