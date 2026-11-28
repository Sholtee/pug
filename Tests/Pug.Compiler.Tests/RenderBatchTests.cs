/********************************************************************************
* RenderBatchTests.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;

using Moq;
using NUnit.Framework;

namespace Pug.Compiler.Tests
{
    using Compilation;

    [TestFixture]
    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "NUnit constructs the fixture.")]
    internal sealed partial class RenderBatchTests
    {
        private Mock<ITemplateCompiler> _compiler = null!;

        private Mock<Action<string, byte[]>> _flushOutput = null!;

        private static string Root => Path.Combine(TestContext.CurrentContext.TestDirectory, nameof(RenderBatchTests));

        private static string Template => Path.Combine(Root, "page.pug");

        private RenderBatch Plan(params string[] arguments) => PlanBatch
        (
            Root,
            Root,
            TextWriter.Null,
            [
                "--template",
                Template,
                .. arguments
            ]
        );

        private void VerifyOutput(string output, string relativePath, string expected)
        {
            string destination = Path.GetFullPath(relativePath, output);
            byte[] bytes = Encoding.UTF8.GetBytes(expected);
            _flushOutput.Verify
            (
                flush => flush(destination, bytes),
                Times.Once()
            );
        }

        [SetUp]
        public void SetUp()
        {
            _compiler = new Mock<ITemplateCompiler>(MockBehavior.Strict);
            _compiler
                .SetupGet(compiler => compiler.Options)
                .Returns
                (
                    CompilationOptions.Default with
                    {
                        SourceFactory = static _ => TextReader.Null
                    }
                );

            _flushOutput = new Mock<Action<string, byte[]>>(MockBehavior.Loose);
        }
    }
}
