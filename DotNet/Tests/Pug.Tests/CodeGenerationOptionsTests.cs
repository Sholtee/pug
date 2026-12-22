/********************************************************************************
* CodeGenerationOptionsTests.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class CodeGenerationOptionsTests
    {
        [Test]
        public void Default_ShouldUseDefaultInternalVariableNamePrefix()
        {
            Assert.That(CodeGenerationOptions.Default.InternalVariableNamePrefix, Is.EqualTo(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
        }

        [Test]
        public void Default_ShouldUseDefaultMaxInheritanceExpansionTokens()
        {
            Assert.That(CodeGenerationOptions.Default.MaxInheritanceExpansionTokens, Is.EqualTo(CodeGenerationOptions.DefaultMaxInheritanceExpansionTokens));
        }

        [Test]
        public void MaxInheritanceExpansionTokens_ShouldRejectNegativeValues() => Assert.Throws<ArgumentOutOfRangeException>
        (
            static () => new CodeGenerationOptions
            {
                MaxInheritanceExpansionTokens = -1
            }
        );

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
        public void InternalVariableNamePrefix_NullShouldThrow() => Assert.Throws<ArgumentException>
        (
            static () => new CodeGenerationOptions { InternalVariableNamePrefix = null! }
        );

        [TestCase("")]
        [TestCase("not-valid-")]
        public void InternalVariableNamePrefix_InvalidPrefixShouldThrow(string value) => Assert.Throws<ArgumentException>
        (
            () => new CodeGenerationOptions { InternalVariableNamePrefix = value }
        );
    }
}
