/********************************************************************************
* LoweringRequestTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed class LoweringRequestTests
    {
        private sealed class TestData;

        [Test]
        public void Constructor_ShouldConvertReflectionBackedType()
        {
            LoweringRequest request = new(typeof(TestData));

            Assert.That
            (
                request.DataType.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::Pug.ASTLowerer.Tests.LoweringRequestTests.TestData")
            );
        }

        [Test]
        public void Constructor_ShouldRegisterReflectionBackedType()
        {
            CompilationContext compilationContext = CompilationContext.CreateDefault();

            _ = new LoweringRequest(typeof(TestData), compilationContext);

            Assert.That(compilationContext.Types, Does.Contain(typeof(TestData)));
        }

        [Test]
        public void Constructor_ShouldRegisterReflectionBackedTypeAssembly()
        {
            CompilationContext compilationContext = CompilationContext.CreateDefault();

            _ = new LoweringRequest(typeof(TestData), compilationContext);

            Assert.That(compilationContext.References.Select(static reference => reference.Display), Does.Contain(typeof(TestData).Assembly.Location).IgnoreCase);
        }
    }
}
