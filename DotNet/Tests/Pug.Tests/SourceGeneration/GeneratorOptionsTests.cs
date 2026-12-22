/********************************************************************************
* GeneratorOptionsTests.cs                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class GeneratorOptionsTests : SourceGenerationTestsBase
    {
        private static GeneratorOptions Read(string? projectDirectory, string? prefix = null, string? maxExpansionTokens = null) => GeneratorOptions.FromAnalyzerConfigOptions
        (
            CreateAnalyzerConfigOptions(projectDirectory, prefix, maxExpansionTokens)
        );

        [SuppressMessage("Usage", "CA2208:Instantiate argument exceptions correctly", Justification = "Reproduces the parameter name in the original configuration error.")]
        private static string GetArgumentExceptionMessage(string message, string parameterName = "value") => new ArgumentException(message, parameterName).Message;

        [Test]
        public static void IsValid_ShouldRequireProjectDirectory()
        {
            Assert.That(new GeneratorOptions().IsValid, Is.False);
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

        [TestCase("")]
        [TestCase(null)]
        public static void FromAnalyzerConfigOptions_ShouldUseDefaultForUnspecifiedPrefix(string? prefix)
        {
            GeneratorOptions options = Read(Path.GetTempPath(), prefix);

            Assert.That(options.InternalVariableNamePrefix, Is.EqualTo(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
        }

        [TestCase(null, CodeGenerationOptions.DefaultMaxInheritanceExpansionTokens)]
        [TestCase("", CodeGenerationOptions.DefaultMaxInheritanceExpansionTokens)]
        [TestCase("0", 0)]
        [TestCase("20000", 20_000)]
        public static void FromAnalyzerConfigOptions_ShouldResolveInheritanceExpansionLimit(string? value, int expected)
        {
            GeneratorOptions options = Read
            (
                Path.GetTempPath(),
                maxExpansionTokens: value
            );

            Assert.That(options.MaxInheritanceExpansionTokens, Is.EqualTo(expected));
        }

        [TestCase("-1")]
        [TestCase("2147483648")]
        [TestCase("invalid")]
        public static void FromAnalyzerConfigOptions_ShouldReportInvalidInheritanceExpansionLimit(string value)
        {
            GeneratorOptions options = Read
            (
                Path.GetTempPath(),
                maxExpansionTokens: value
            );

            AssertDiagnostic
            (
                options,
                "PUG903",
                GetArgumentExceptionMessage(Resources.SourceGenerator_InvalidMaxInheritanceExpansionTokens, "options"),
                Location.None
            );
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
                "PUG903",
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
                "PUG903",
                GetArgumentExceptionMessage(Resources.CodeGenerationOptions_InvalidInternalVariableNamePrefix),
                Location.None
            );
        }

        [Test]
        public static void FromAnalyzerConfigOptions_ShouldKeepValidSettingsWhenThePrefixIsInvalid()
        {
            string projectDirectory = Path.GetTempPath();
            GeneratorOptions options = Read(projectDirectory, "invalid-", "42");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(options.IsValid, Is.False);
                    Assert.That(options.MaxInheritanceExpansionTokens, Is.EqualTo(42));
                    Assert.That(options.ProjectDirectory, Is.EqualTo(projectDirectory));
                }
            );
        }

        [Test]
        public static void FromAnalyzerConfigOptions_ShouldRecordEveryInvalidSetting()
        {
            GeneratorOptions options = Read("relative/path", "invalid-", "-1");
            string[] expectedMessages =
            [
                GetArgumentExceptionMessage(Resources.SourceGenerator_InvalidMaxInheritanceExpansionTokens, "options"),
                GetArgumentExceptionMessage(Resources.CodeGenerationOptions_InvalidInternalVariableNamePrefix),
                GetArgumentExceptionMessage(Resources.SourceGenerator_InvalidProjectDirectory)
            ];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(options.IsValid, Is.False);
                    Assert.That(options.Diagnostics!.Select(static diagnostic => diagnostic.Id), Is.All.EqualTo("PUG903"));
                    Assert.That
                    (
                        options.Diagnostics!.Select(static diagnostic => diagnostic.GetMessage(Resources.Culture)),
                        Is.EqualTo(expectedMessages)
                    );
                }
            );
        }
    }
}
