/********************************************************************************
* ProgramTests.Compilation.cs                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.IO.Pipes;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tooling.Ipc.Tests
{
    internal sealed partial class ProgramTests
    {
        private const string
            c_greetingPath = "PugFiles/Greeting.pug",
            c_invalidPath = "PugFiles/Invalid.pug";

        private static Task<CreateCompilerResult> CreateCompilerAsync(NamedPipeClientStream client, RpcFraming framing) => SendRequestAsync<CreateCompilerResult>
        (
            client,
            framing,
            RpcMethods.CreateCompiler,
            "create",
            new CreateCompilerParams(TestContext.CurrentContext.TestDirectory)
        );

        private static async Task<CompileFileResult> CompileAsync(NamedPipeClientStream client, RpcFraming framing, string path)
        {
            CreateCompilerResult compiler = await CreateCompilerAsync(client, framing).ConfigureAwait(false);
            return await CompileAsync(client, framing, compiler.CompilerHandle, path).ConfigureAwait(false);
        }

        private static Task<CompileFileResult> CompileAsync(NamedPipeClientStream client, RpcFraming framing, long compiler, string path) => SendRequestAsync<CompileFileResult>
        (
            client,
            framing,
            RpcMethods.CompileFile,
            "compile",
            new CompileFileParams(compiler, path)
        );

        [Test]
        public async Task Compile_ShouldReturnACompilationHandle()
        {
            using NamedPipeClientStream client = await ConnectAsync().ConfigureAwait(false);
            RpcFraming framing = new(client);
            CompileFileResult result = await CompileAsync(client, framing, c_greetingPath).ConfigureAwait(false);

            Assert.That(result.CompilationHandle, Is.Positive);
            Assert.That(result.Diagnostics, Is.Empty);
        }

        [Test]
        public async Task Compile_ShouldReportTemplateErrors()
        {
            using NamedPipeClientStream client = await ConnectAsync().ConfigureAwait(false);
            RpcFraming framing = new(client);
            CompileFileResult result = await CompileAsync(client, framing, c_invalidPath).ConfigureAwait(false);

            Assert.That(result.CompilationHandle, Is.Null);
            Assert.That
            (
                result.Diagnostics,
                Has.Some.Matches<Diagnostic>(diagnostic => diagnostic is { Code: "CS0103", Severity: DiagnosticSeverity.Error })
            );
        }

        [Test]
        public async Task Compile_ShouldMatchConcurrentResultsToTheirRequests()
        {
            using NamedPipeClientStream client = await ConnectAsync().ConfigureAwait(false);
            RpcFraming framing = new(client);
            CreateCompilerResult compiler = await CreateCompilerAsync(client, framing).ConfigureAwait(false);
            string invalidId = s_workerIds[0];

            Dictionary<string, CompileFileResult> replies = await SendConcurrentRequestsAsync<CompileFileResult>
            (
                client,
                framing,
                RpcMethods.CompileFile,
                id => new CompileFileParams(compiler.CompilerHandle, id == invalidId ? c_invalidPath : c_greetingPath)
            )
            .ConfigureAwait(false);

            Assert.That(replies[invalidId].CompilationHandle, Is.Null);
            Assert.That
            (
                replies
                    .Where(reply => reply.Key != invalidId)
                    .Select(reply => reply.Value.CompilationHandle),
                Is.All.Positive
            );
        }
    }
}
