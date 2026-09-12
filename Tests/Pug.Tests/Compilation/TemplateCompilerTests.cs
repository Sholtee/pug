/********************************************************************************
* TemplateCompilerTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Text;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal static class TemplateCompilerTests
    {
        [Test]
        public static async Task Compile_StreamShouldRenderAndLeaveSourceOpen()
        {
            CompilationOptions options = new()
            {
                References = [typeof(TemplateCompilerTests).Assembly]
            };
            TemplateCompiler compiler = new(options);
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p Stream"));
            using MemoryStream output = new();

            RenderDelegate render = compiler.Compile(source);
            await render(output, new Options()).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>Stream</p>"));
                    Assert.That(source.CanRead, Is.True);
                }
            );
        }

        [Test]
        public static async Task Compile_GenericStreamShouldRenderDataAndLeaveSourceOpen()
        {
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p= ElementName"));
            using MemoryStream output = new();

            RenderDelegate<TemplateData> render = new TemplateCompiler(CompilationOptions.Default).Compile<TemplateData>(source);
            await render(output, new Options<TemplateData>(new TemplateData())).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>aside</p>"));
                    Assert.That(source.CanRead, Is.True);
                }
            );
        }

        [Test]
        public static async Task CompileText_ShouldRender()
        {
            RenderDelegate render = new TemplateCompiler(CompilationOptions.Default).CompileText("p Text");
            using MemoryStream output = new();

            await render(output, new Options()).ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>Text</p>"));
        }

        [Test]
        public static async Task CompileText_GenericShouldRenderData()
        {
            RenderDelegate<TemplateData> render = new TemplateCompiler(CompilationOptions.Default).CompileText<TemplateData>("p= ElementName");
            using MemoryStream output = new();

            await render(output, new Options<TemplateData>(new TemplateData())).ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>aside</p>"));
        }

        [Test]
        public static async Task CompileFile_ShouldRender()
        {
            string path = Path.GetTempFileName();

            try
            {
                using (StreamWriter writer = File.CreateText(path))
                    await writer.WriteAsync("p File").ConfigureAwait(false);

                RenderDelegate render = new TemplateCompiler(CompilationOptions.Default).CompileFile(path);
                using MemoryStream output = new();

                await render(output, new Options()).ConfigureAwait(false);

                Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>File</p>"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public static async Task CompileFile_GenericShouldRenderData()
        {
            string path = Path.GetTempFileName();

            try
            {
                using (StreamWriter writer = File.CreateText(path))
                    await writer.WriteAsync("p= ElementName").ConfigureAwait(false);

                RenderDelegate<TemplateData> render = new TemplateCompiler(CompilationOptions.Default).CompileFile<TemplateData>(path);
                using MemoryStream output = new();

                await render(output, new Options<TemplateData>(new TemplateData())).ConfigureAwait(false);

                Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>aside</p>"));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
