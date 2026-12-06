/********************************************************************************
* ProgramTests.Rendering.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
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
            using NamedPipeClientStream client = await ConnectAsync().ConfigureAwait(false);
            RpcFraming framing = new(client);
            CompileFileResult compilation = await CompileAsync(client, framing, "Greeting.pug").ConfigureAwait(false);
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
        public async Task Render_ShouldKeepConcurrentModelsSeparate()
        {
            using NamedPipeClientStream client = await ConnectAsync().ConfigureAwait(false);
            RpcFraming framing = new(client);
            CompileFileResult compilation = await CompileAsync(client, framing, "Greeting.pug").ConfigureAwait(false);
            Assert.That(compilation.CompilationHandle, Is.Not.Null);

            Dictionary<string, RenderResult> replies = await SendConcurrentRequestsAsync<RenderResult>
            (
                client,
                framing,
                RpcMethods.Render,
                id => new RenderParams(compilation.CompilationHandle!.Value)
                {
                    Data = { ["name"] = id }
                }
            )
            .ConfigureAwait(false);

            foreach ((string id, RenderResult result) in replies)
                Assert.That(result.Html, Is.EqualTo($"<p>{id}</p>"));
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
