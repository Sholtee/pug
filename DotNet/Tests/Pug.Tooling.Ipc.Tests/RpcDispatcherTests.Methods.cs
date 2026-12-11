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

namespace Pug.Tooling.Ipc.Tests
{
    internal sealed partial class RpcDispatcherTests
    {
        [Test]
        public async Task WithHandler_ShouldLeaveOriginalDispatcherUnchanged()
        {
            RpcDispatcher
                original = new(),
                extended = original.WithHandler("echo", (HandleParams input, CancellationToken cancellation) => Task.FromResult(input.Handle));

            const string c_request = """{"params":{"handle":1},"id":"a","jsonrpc":"2.0","method":"echo"}""";

            JsonNode
                missing = await DispatchAsync(original, c_request).ConfigureAwait(false),
                echo = await DispatchAsync(extended, c_request).ConfigureAwait(false);

            AssertReply(missing, $$$"""{"jsonrpc":"2.0","id":"a","error":{"code":{{{RpcErrorCode.MethodNotFound:D}}},"message":"Method not found","data":null}}""");
            AssertReply(echo, """{"jsonrpc":"2.0","id":"a","result":1}""");
        }

        [TestCase("echo", 9_007_199_254_740_993L)]
        [TestCase("tag", -9_007_199_254_740_993L)]
        public async Task WithHandler_ShouldRouteMethodsSharingAParameterType(string method, long expected)
        {
            RpcDispatcher dispatcher = new RpcDispatcher()
                .WithHandler
                (
                    "echo",
                    (HandleParams input, CancellationToken _) => Task.FromResult(input.Handle)
                )
                .WithHandler
                (
                    "tag",
                    (HandleParams input, CancellationToken _) => Task.FromResult(-input.Handle)
                );

            JsonNode reply = await DispatchAsync(dispatcher, $$$"""{"params":{"handle":9007199254740993},"method":"{{{method}}}","jsonrpc":"2.0","id":"a"}""").ConfigureAwait(false);

            AssertReply(reply, $$$"""{"jsonrpc":"2.0","id":"a","result":{{{expected}}}}""");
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
                    new CreateCompilerResult(1)
                );

            JsonNode reply = await DispatchAsync(dispatcher, $$$"""{"jsonrpc":"2.0","id":"1","method":"compiler.create","params":{"workingDirectory":{{{JsonSerializer.Serialize(directory)}}}}}""")
                .ConfigureAwait(false);

            AssertReply(reply, """{"jsonrpc":"2.0","id":"1","result":{"compilerHandle":1}}""");
        }

        [Test]
        public async Task DispatchAsync_ShouldPreserveCompilationDiagnosticsInReportingOrder()
        {
            Diagnostic[] diagnostics =
            [
                new Diagnostic("W1", "Unused", DiagnosticSeverity.Warning, null, null),
                new Diagnostic("E1", "Missing", DiagnosticSeverity.Error, new SourceLocation(2, 1), new SourceDocument("view", null))
            ];
            MockHandler<CompileFileParams, CompileFileResult>(RpcMethods.CompileFile, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new CompileFileParams(1, "view.pug"), CancellationToken.None)
                )
                .ReturnsAsync
                (
                    new CompileFileResult(null, diagnostics)
                );

            JsonNode reply = await DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"2","method":"compiler.compileFile","params":{"handle":1,"path":"view.pug"}}""")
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
                        It.Is<RenderParams>(parameters => parameters.Handle == 2 && JsonNode.DeepEquals(parameters.Data, JsonNode.Parse(expectedData))),
                        CancellationToken.None
                    )
                )
                .ReturnsAsync
                (
                    new RenderResult("<p>Hi</p>")
                );
            string request = $$$"""{"jsonrpc":"2.0","id":"r","method":"compilation.render","params":{"handle":2{{{dataField}}}}}""";

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);

            AssertReply(reply, """{"jsonrpc":"2.0","id":"r","result":{"html":"<p>Hi</p>"}}""");
        }
    }
}
