/********************************************************************************
* RenderBatchTests.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.IO;

using Moq;
using NUnit.Framework;

namespace Pug.Compiler.Tests
{
    using Compilation;

    [TestFixture]
    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "NUnit constructs the fixture.")]
    internal sealed partial class RenderBatchTests
    {
        private DirectoryInfo _workspace = null!;

        private Mock<ITemplateCompiler> _compiler = null!;

        private string Template => Path.Combine(_workspace.FullName, "page.pug");

        private RenderBatch Plan(params string[] arguments) => PlanBatch
        (
            _workspace.FullName,
            _workspace.FullName,
            TextWriter.Null,
            [
                "--template",
                Template,
                .. arguments
            ]
        );

        [SetUp]
        public void SetUp()
        {
            _workspace = Directory.CreateDirectory
            (
                Path.Combine(TestContext.CurrentContext.TestDirectory, Path.GetRandomFileName())
            );
            File.WriteAllText(Template, "");

            _compiler = new Mock<ITemplateCompiler>(MockBehavior.Strict);
            _compiler
                .SetupGet(compiler => compiler.Options)
                .Returns(CompilationOptions.Default);
        }

        [TearDown]
        public void TearDown() => _workspace.Delete(recursive: true);
    }
}
