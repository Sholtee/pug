/********************************************************************************
* CodeGenerationOptionsTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

using Pug.SourceGeneration;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class CodeGenerationOptionsTests
    {
        private sealed class TestAnalyzerConfigOptions(IReadOnlyDictionary<string, string> options) : AnalyzerConfigOptions
        {
            public override IEnumerable<string> Keys => options.Keys;

            public override bool TryGetValue(string key, out string value)
            {
                bool result = options.TryGetValue(key, out string? configuredValue);
                value = configuredValue!;
                return result;
            }
        }

        [Test]
        public void Constructor_ShouldUseDefaultInternalVariableNamePrefix()
        {
            CodeGenerationOptions options = new();

            Assert.That(options.InternalVariableNamePrefix, Is.EqualTo(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
        }

        [Test]
        public void InternalVariableNamePrefix_ShouldAcceptValidPrefix()
        {
            CodeGenerationOptions options = new()
            {
                InternalVariableNamePrefix = "_custom_"
            };

            Assert.That(options.InternalVariableNamePrefix, Is.EqualTo("_custom_"));
        }

        [Test]
        public void InternalVariableNamePrefix_NullShouldThrow() => Assert.Throws<ArgumentNullException>
        (
            static () => new CodeGenerationOptions { InternalVariableNamePrefix = null! }
        );

        [TestCase("")]
        [TestCase("not-valid-")]
        public void InternalVariableNamePrefix_InvalidPrefixShouldThrow(string value) => Assert.Throws<ArgumentException>
        (
            () => new CodeGenerationOptions { InternalVariableNamePrefix = value }
        );

        [Test]
        public void FromAnalyzerConfigOptions_MissingPropertyShouldUseDefault()
        {
            CodeGenerationOptions options = CodeGenerationOptions.FromAnalyzerConfigOptions
            (
                new TestAnalyzerConfigOptions(new Dictionary<string, string>())
            );

            Assert.That(options.InternalVariableNamePrefix, Is.EqualTo(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
        }

        [Test]
        public void FromAnalyzerConfigOptions_EmptyPropertyShouldUseDefault()
        {
            CodeGenerationOptions options = CodeGenerationOptions.FromAnalyzerConfigOptions
            (
                new TestAnalyzerConfigOptions
                (
                    new Dictionary<string, string>
                    {
                        ["build_property.PugInternalVariableNamePrefix"] = string.Empty
                    }
                )
            );

            Assert.That(options.InternalVariableNamePrefix, Is.EqualTo(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
        }

        [Test]
        public void FromAnalyzerConfigOptions_PropertyShouldOverrideDefault()
        {
            CodeGenerationOptions options = CodeGenerationOptions.FromAnalyzerConfigOptions
            (
                new TestAnalyzerConfigOptions
                (
                    new Dictionary<string, string>
                    {
                        ["build_property.PugInternalVariableNamePrefix"] = "_custom_"
                    }
                )
            );

            Assert.That(options.InternalVariableNamePrefix, Is.EqualTo("_custom_"));
        }
    }
}
