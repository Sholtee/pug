/********************************************************************************
* RpcDispatcherTests.Methods.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Ipc.Tests
{
    internal sealed partial class RpcDispatcherTests
    {
        [Test]
        public async Task WithHandler_ShouldLeaveOriginalDispatcherUnchanged()
        {
            RpcDispatcher
                original = new(),
                extended = original.WithHandler("echo", (CompilerParams input, CancellationToken cancellation) => Task.FromResult(input.CompilerHandle));

            const string c_request = """{"params":{"compilerHandle":"c1"},"id":"a","jsonrpc":"2.0","method":"echo"}""";

            JsonNode
                missing = await DispatchAsync(original, c_request).ConfigureAwait(false),
                echo = await DispatchAsync(extended, c_request).ConfigureAwait(false);

            AssertReply(missing, """{"jsonrpc":"2.0","id":"a","error":{"code":-32601,"message":"Method not found","data":null}}""");
            AssertReply(echo, """{"jsonrpc":"2.0","id":"a","result":"c1"}""");
        }

        [TestCase("echo", "c1")]
        [TestCase("tag", "#c1")]
        public async Task WithHandler_ShouldRouteMethodsSharingAParameterType(string method, string expected)
        {
            RpcDispatcher dispatcher = new RpcDispatcher()
                .WithHandler
                (
                    "echo",
                    (CompilerParams input, CancellationToken _) => Task.FromResult(input.CompilerHandle)
                )
                .WithHandler
                (
                    "tag",
                    (CompilerParams input, CancellationToken _) => Task.FromResult("#" + input.CompilerHandle)
                );

            JsonNode reply = await DispatchAsync(dispatcher, $$$"""{"params":{"compilerHandle":"c1"},"method":"{{{method}}}","jsonrpc":"2.0","id":"a"}""").ConfigureAwait(false);

            AssertReply(reply, $$$"""{"jsonrpc":"2.0","id":"a","result":"{{{expected}}}"}""");
        }

        [Test]
        public async Task DispatchAsync_ShouldCreateACompilerWithAnAbsoluteWorkingDirectory()
        {
            string directory = Path.GetFullPath("templates");
            MockHandler<CreateCompilerParams, CreateCompilerResult>(RpcMethods.CreateCompiler, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new CreateCompilerParams(directory), CancellationToken.None)
                )
                .ReturnsAsync
                (
                    new CreateCompilerResult("c1")
                );

            JsonNode reply = await DispatchAsync(dispatcher, $$$"""{"jsonrpc":"2.0","id":"1","method":"compiler.create","params":{"workingDirectory":{{{JsonSerializer.Serialize(directory)}}}}}""")
                .ConfigureAwait(false);

            AssertReply(reply, """{"jsonrpc":"2.0","id":"1","result":{"compilerHandle":"c1"}}""");
        }

        [Test]
        public async Task DispatchAsync_ShouldPreserveCompilationDiagnosticsInReportingOrder()
        {
            RpcDiagnostic[] diagnostics =
            [
                new RpcDiagnostic("W1", "Unused", "warning", null, null),
                new RpcDiagnostic("E1", "Missing", "error", new RpcLocation(2, 1), new RpcDocument("view", null))
            ];
            MockHandler<CompileFileParams, CompileFileResult>(RpcMethods.CompileFile, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new CompileFileParams("c", "view.pug"), CancellationToken.None)
                )
                .ReturnsAsync
                (
                    new CompileFileResult(null, diagnostics)
                );

            JsonNode reply = await DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"2","method":"compiler.compileFile","params":{"compilerHandle":"c","path":"view.pug"}}""")
                .ConfigureAwait(false);

            AssertReply
            (
                reply,
                """
                {"jsonrpc":"2.0","id":"2","result":{"compilationHandle":null,"diagnostics":[
                    {"code":"W1","message":"Unused","severity":"warning","location":null,"document":null},
                    {"code":"E1","message":"Missing","severity":"error","location":{"line":2,"column":1},"document":{"name":"view","filePath":null}}
                ]}}
                """
            );
        }

        [TestCase("", "{}")]
        [TestCase(""","data":{"title":"Hi","rows":[1,null]}""", """{"title":"Hi","rows":[1,null]}""")]
        public async Task DispatchAsync_ShouldBindRenderData(string dataField, string expectedData)
        {
            MockHandler<RenderParams, RenderResult>(RpcMethods.Render, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler
                    (
                        It.Is<RenderParams>(parameters => parameters.CompilationHandle == "t" && JsonNode.DeepEquals(parameters.Data, JsonNode.Parse(expectedData))),
                        CancellationToken.None
                    )
                )
                .ReturnsAsync
                (
                    new RenderResult("<p>Hi</p>")
                );
            string request = $$$"""{"jsonrpc":"2.0","id":"r","method":"compilation.render","params":{"compilationHandle":"t"{{{dataField}}}}}""";

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);

            AssertReply(reply, """{"jsonrpc":"2.0","id":"r","result":{"html":"<p>Hi</p>"}}""");
        }
    }
}
