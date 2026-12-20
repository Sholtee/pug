/********************************************************************************
* RenderBatchTests.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tooling.Cli.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed partial class RenderBatchTests
    {
        private Mock<ITemplateCompiler> _compiler = null!;

        private Mock<Func<string, byte[], int, Task>> _flushOutput = null!;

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
                flush => flush
                (
                    destination,
                    It.Is<byte[]>(buffer => buffer.Take(bytes.Length).SequenceEqual(bytes)),
                    bytes.Length
                ),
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

            _flushOutput = new Mock<Func<string, byte[], int, Task>>(MockBehavior.Loose);
        }
    }
}
