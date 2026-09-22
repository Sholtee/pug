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
        public void Default_ShouldUseDefaultInternalVariableNamePrefix()
        {
            Assert.That(CodeGenerationOptions.Default.InternalVariableNamePrefix, Is.EqualTo(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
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
