/********************************************************************************
* ProgramTests.HandleRelease.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.Loader;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tooling.Ipc.Tests
{
    internal sealed partial class ProgramTests
    {
        #region Private
        private static AssemblyLoadContext GetTemplateContext() => AssemblyLoadContext.All.Single
        (
            context => context.Assemblies.Any
            (
                assembly => assembly.FullName!.StartsWith("Pug.Generated.", StringComparison.Ordinal)
            )
        );

        private static async Task AssertGreetingAsync(NamedPipeClientStream client, RpcFraming framing, long handle)
        {
            RenderResult result = await SendRequestAsync<RenderResult>
            (
                client,
                framing,
                RpcMethods.Render,
                "render",
                new RenderParams(handle)
                {
                    Data = { ["name"] = "Ada" }
                }
            )
            .ConfigureAwait(false);

            Assert.That(result.Html, Is.EqualTo("<p>Ada</p>"));
        }

        private static async Task ReleaseHandleAsync(NamedPipeClientStream client, RpcFraming framing, long handle)
        {
            RpcReply reply = await SendRequestAsync
            (
                client,
                framing,
                RpcMethods.ReleaseHandle,
                "release",
                new HandleParams(handle)
            )
            .ConfigureAwait(false);

            Assert.That(reply.Result.ValueKind, Is.EqualTo(JsonValueKind.Null));
        }
        #endregion

        [Test]
        public async Task ReleaseHandle_ShouldRejectCompilationWithAReleasedCompiler()
        {
            using NamedPipeClientStream client = await ConnectAsync().ConfigureAwait(false);
            RpcFraming framing = new(client);
            CreateCompilerResult compiler = await CreateCompilerAsync(client, framing).ConfigureAwait(false);
            await ReleaseHandleAsync(client, framing, compiler.CompilerHandle).ConfigureAwait(false);

            RpcReply reply = await SendRequestAsync
            (
                client,
                framing,
                RpcMethods.CompileFile,
                "compile",
                new CompileFileParams(compiler.CompilerHandle, c_greetingPath)
            )
            .ConfigureAwait(false);

            Assert.That(reply.Error?.Code, Is.EqualTo(RpcErrorCode.UnknownHandle));
        }

        [TestCase(RpcMethods.Render)]
        [TestCase(RpcMethods.ReleaseHandle)]
        public async Task ReleaseHandle_ShouldRejectRequestsForAReleasedCompilation(string method)
        {
            using NamedPipeClientStream client = await ConnectAsync().ConfigureAwait(false);
            RpcFraming framing = new(client);
            CompileFileResult compilation = await CompileAsync(client, framing, c_greetingPath).ConfigureAwait(false);
            long handle = compilation.CompilationHandle!.Value;
            await ReleaseHandleAsync(client, framing, handle).ConfigureAwait(false);

            RpcReply reply = await SendRequestAsync
            (
                client,
                framing,
                method,
                "retry",
                new HandleParams(handle)
            )
            .ConfigureAwait(false);

            Assert.That(reply.Error?.Code, Is.EqualTo(RpcErrorCode.UnknownHandle));
        }

        [Test]
        public async Task ReleaseHandle_ShouldKeepExistingCompilationsRenderable()
        {
            using NamedPipeClientStream client = await ConnectAsync().ConfigureAwait(false);
            RpcFraming framing = new(client);
            CreateCompilerResult compiler = await CreateCompilerAsync(client, framing).ConfigureAwait(false);
            CompileFileResult compilation = await CompileAsync(client, framing, compiler.CompilerHandle, c_greetingPath).ConfigureAwait(false);
            await ReleaseHandleAsync(client, framing, compiler.CompilerHandle).ConfigureAwait(false);

            await AssertGreetingAsync(client, framing, compilation.CompilationHandle!.Value).ConfigureAwait(false);
        }

        [Test]
        public async Task ReleaseHandle_ShouldAllowCollectionAfterDynamicAccess()
        {
            using NamedPipeClientStream client = await ConnectAsync().ConfigureAwait(false);
            RpcFraming framing = new(client);
            CreateCompilerResult compiler = await CreateCompilerAsync(client, framing).ConfigureAwait(false);
            CompileFileResult first = await CompileAsync(client, framing, compiler.CompilerHandle, c_greetingPath).ConfigureAwait(false);
            WeakReference context = new
            (
                GetTemplateContext(),
                trackResurrection: true
            );
            await AssertGreetingAsync(client, framing, first.CompilationHandle!.Value).ConfigureAwait(false);

            CompileFileResult second = await CompileAsync(client, framing, compiler.CompilerHandle, c_greetingPath).ConfigureAwait(false);
            await ReleaseHandleAsync(client, framing, first.CompilationHandle!.Value).ConfigureAwait(false);

            for (int i = 0; i < 10 && context.IsAlive; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            Assert.That(context.IsAlive, Is.False);
            await AssertGreetingAsync(client, framing, second.CompilationHandle!.Value).ConfigureAwait(false);
        }

        [Test]
        public async Task Disconnect_ShouldUnloadRemainingCompilations()
        {
            (Task<int> exit, string endpoint) = await StartReadyAsync().ConfigureAwait(false);
            AssemblyLoadContext context;
            using (NamedPipeClientStream client = Client(endpoint))
            {
                await client.ConnectAsync(Deadline).ConfigureAwait(false);
                RpcFraming framing = new(client);
                await CompileAsync(client, framing, c_greetingPath).ConfigureAwait(false);
                context = GetTemplateContext();
            }

            await exit.ConfigureAwait(false);
            Assert.That(AssemblyLoadContext.All, Does.Not.Contain(context));
        }
    }
}
