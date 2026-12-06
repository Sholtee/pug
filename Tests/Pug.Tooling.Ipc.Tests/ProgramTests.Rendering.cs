/********************************************************************************
* ProgramTests.Rendering.cs                                                     *
*                                                                               *
* Author: Codex                                                                 *
********************************************************************************/
using System.IO;
using System.IO.Pipes;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tooling.Ipc.Tests
{
    internal sealed partial class ProgramTests
    {
        #region Private
        private async Task<RenderResult> RenderAsync(string name, string? outputPath = null)
        {
            (_, string endpoint) = await StartReadyAsync().ConfigureAwait(false);
            using NamedPipeClientStream client = Client(endpoint);
            await client.ConnectAsync(Deadline).ConfigureAwait(false);
            RpcFraming framing = new(client);

            CreateCompilerResult compiler = await SendRequestAsync<CreateCompilerResult>
            (
                client,
                framing,
                RpcMethods.CreateCompiler,
                "create",
                new CreateCompilerParams(TestContext.CurrentContext.TestDirectory)
            )
            .ConfigureAwait(false);
            CompileFileResult compilation = await SendRequestAsync<CompileFileResult>
            (
                client,
                framing,
                RpcMethods.CompileFile,
                "compile",
                new CompileFileParams(compiler.CompilerHandle, "Greeting.pug")
            )
            .ConfigureAwait(false);
            Assert.That(compilation.CompilationHandle, Is.Not.Null);

            return await SendRequestAsync<RenderResult>
            (
                client,
                framing,
                RpcMethods.Render,
                "render",
                new RenderParams(compilation.CompilationHandle!.Value)
                {
                    Data = { ["name"] = name },
                    OutputPath = outputPath
                }
            )
            .ConfigureAwait(false);
        }
        #endregion

        [Test]
        public async Task Render_ShouldReturnHtml()
        {
            RenderResult result = await RenderAsync("Ada").ConfigureAwait(false);

            Assert.That(result.Html, Is.EqualTo("<p>Ada</p>"));
        }

        [Test]
        public async Task Render_ShouldWriteHtmlToFile()
        {
            string
                outputPath = Path.GetRandomFileName(),
                destination = Path.Combine(TestContext.CurrentContext.TestDirectory, outputPath);

            try
            {
                RenderResult result = await RenderAsync("Lin", outputPath).ConfigureAwait(false);

                Assert.That(result.OutputPath, Is.EqualTo(destination));
                Assert.That(await File.ReadAllTextAsync(destination, Deadline).ConfigureAwait(false), Is.EqualTo("<p>Lin</p>"));
            }
            finally
            {
                File.Delete(destination);
            }
        }
    }
}
