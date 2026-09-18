/********************************************************************************
* CodeGenerationOptionsTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class CodeGenerationOptionsTests
    {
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
    }
}
