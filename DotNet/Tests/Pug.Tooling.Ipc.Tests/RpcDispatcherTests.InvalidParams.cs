/********************************************************************************
* RpcDispatcherTests.InvalidParams.cs                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;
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
        private static JsonArray AssertInvalidParams(JsonNode reply)
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(reply["jsonrpc"]?.GetValue<string>(), Is.EqualTo("2.0"));
                Assert.That(reply["id"]?.GetValue<string>(), Is.EqualTo("7"));
                Assert.That(reply.AsObject().ContainsKey("result"), Is.False);
                Assert.That(reply["error"]?["code"]?.Deserialize<RpcErrorCode>(), Is.EqualTo(RpcErrorCode.InvalidParams));
                Assert.That(reply["error"]?["message"]?.GetValue<string>(), Is.Not.Null.And.Not.Empty);
            }

            return reply["error"]!["data"]!.AsArray();
        }

        [TestCase("null", "$")]
        [TestCase("[]", "$")]
        [TestCase("42", "$")]
        [TestCase("""{"handle":"1","path":"x"}""", "$.handle")]
        [TestCase("""{"handle":1,"path":"x","unknown":true}""", "$.unknown")]
        [TestCase("""{"Handle":1,"path":"x"}""", "$.Handle")]
        [TestCase("""{"handle":1,"path":""}""", "$.path")]
        [TestCase("""{"handle":0,"path":"x"}""", "$.handle")]
        [TestCase("""{"handle":9223372036854775808,"path":"x"}""", "$.handle")]
        [TestCase("""{"handle":1.5,"path":"x"}""", "$.handle")]
        public async Task DispatchAsync_ShouldIdentifyAnInvalidParameter(string parameters, string path)
        {
            Mock<Func<CompileFileParams, CancellationToken, Task<CompileFileResult>>> handler = MockHandler<CompileFileParams, CompileFileResult>(RpcMethods.CompileFile, out RpcDispatcher dispatcher);
            string request = $$$"""{"params":{{{parameters}}},"method":"compiler.compileFile","jsonrpc":"2.0","id":"7"}""";

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);
            JsonArray errors = AssertInvalidParams(reply);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(errors, Has.Count.EqualTo(1));
                Assert.That(errors[0]?["path"]?.GetValue<string>(), Is.EqualTo(path));
                Assert.That(errors[0]?["message"]?.GetValue<string>(), Is.Not.Null.And.Not.Empty);
            }
            handler.VerifyNoOtherCalls();
        }

        [TestCase("")]
        [TestCase(""","params":{}""")]
        public async Task DispatchAsync_ShouldReportEachMissingRequiredParameter(string paramsField)
        {
            MockHandler<CompileFileParams, CompileFileResult>(RpcMethods.CompileFile, out RpcDispatcher dispatcher);
            string request = $$$"""{"jsonrpc":"2.0","id":"7","method":"compiler.compileFile"{{{paramsField}}}}""";

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);
            JsonArray errors = AssertInvalidParams(reply);

            Assert.That(errors.Select(error => error?["path"]?.GetValue<string>()), Is.EquivalentTo(new[] { "$.handle", "$.path" }));
        }

        [Test]
        public async Task DispatchAsync_ShouldReportTheInvalidFieldForAnAlias()
        {
            Mock<Func<CompileFileParams, CancellationToken, Task<CompileFileResult>>> handler = MockHandler<CompileFileParams, CompileFileResult>(RpcMethods.CompileFile, out RpcDispatcher original);
            RpcDispatcher extended = original.WithHandler("compile", handler.Object);
            JsonNode reply = await DispatchAsync(extended, """{"params":{"path":42},"method":"compile","id":"7","jsonrpc":"2.0"}""")
                .ConfigureAwait(false);

            Assert.That(AssertInvalidParams(reply)[0]?["path"]?.GetValue<string>(), Is.EqualTo("$.path"));
            handler.VerifyNoOtherCalls();
        }

        [Test]
        public async Task DispatchAsync_ShouldExplainARelativeWorkingDirectory()
        {
            MockHandler<CreateCompilerParams, CreateCompilerResult>(RpcMethods.CreateCompiler, out RpcDispatcher dispatcher);

            JsonNode reply = await DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"7","method":"compiler.create","params":{"workingDirectory":"relative"}}""")
                .ConfigureAwait(false);

            AssertReply
            (
                reply,
                $$$"""{"jsonrpc":"2.0","id":"7","error":{"code":{{{RpcErrorCode.InvalidParams:D}}},"message":"Invalid params","data":[{"path":"$.workingDirectory","message":"Supply an absolute working directory."}]}}"""
            );
        }

        [TestCase("[]")]
        [TestCase("null")]
        public async Task DispatchAsync_ShouldRequireAnObjectForRenderData(string data)
        {
            MockHandler<RenderParams, RenderResult>(RpcMethods.Render, out RpcDispatcher dispatcher);
            string request = $$$"""{"jsonrpc":"2.0","id":"7","method":"compilation.render","params":{"handle":2,"data":{{{data}}}}}""";

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);
            JsonArray errors = AssertInvalidParams(reply);

            Assert.That(errors[0]?["path"]?.GetValue<string>(), Is.EqualTo("$.data"));
        }
    }
}
