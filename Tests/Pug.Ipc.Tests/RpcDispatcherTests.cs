/********************************************************************************
* RpcDispatcherTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Ipc.Tests
{
    [TestFixture]
    internal sealed partial class RpcDispatcherTests
    {
        private static Mock<Func<TParams, CancellationToken, Task<TResult>>> MockHandler<TParams, TResult>(string name, out RpcDispatcher dispatcher)
            where TParams : class
        {
            Mock<Func<TParams, CancellationToken, Task<TResult>>> handler = new(MockBehavior.Strict);
            dispatcher = new RpcDispatcher()
                .WithHandler(name, handler.Object);
            return handler;
        }

        private static async Task<JsonNode> DispatchAsync(RpcDispatcher dispatcher, string json, CancellationToken cancellationToken = default)
        {
            byte[]? reply = await dispatcher.DispatchAsync
            (
                Encoding.UTF8.GetBytes(json),
                cancellationToken
            )
            .ConfigureAwait(false);
            Assert.That(reply, Is.Not.Null);
            return JsonNode.Parse(reply)!;
        }

        private static void AssertReply(JsonNode reply, string expected) =>
            Assert.That(JsonNode.DeepEquals(reply, JsonNode.Parse(expected)), Is.True, reply.ToJsonString());

        [TestCase("null")]
        [TestCase("42")]
        [TestCase("""{"jsonrpc":"2.0","id":"1","method":"\uD800"}""")]
        [TestCase("""{"jsonrpc":"2.0","id":"\uD800","method":"compiler.release"}""")]
        [TestCase("""{"jsonrpc":"\uD800","id":"1","method":"compiler.release"}""")]
        [TestCase("""[{"jsonrpc":"2.0","id":"1","method":"compiler.release","params":{"compilerHandle":"c1"}}]""")]
        [TestCase("""{"id":"1","method":"compiler.release"}""")]
        [TestCase("""{"jsonrpc":2,"id":"1","method":"compiler.release"}""")]
        [TestCase("""{"jsonrpc":"1.0","id":"1","method":"compiler.release"}""")]
        [TestCase("""{"jsonrpc":"2.0","id":"1"}""")]
        [TestCase("""{"jsonrpc":"2.0","method":1,"id":"1"}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"compiler.release","id":null}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"compiler.release","id":1}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"compiler.release","id":true}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"compiler.release","id":{}}""")]
        [TestCase("""{"params":42,"method":"compiler.release","jsonrpc":"2.0","id":1}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"compiler.release","id":1.5}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"compiler.release","id":9223372036854775808}""")]
        [TestCase("""{"jsonrpc":"2.0","id":"1","method":"compiler.release","params":{"compilerHandle":"c1"},"extra":true}""")]
        public async Task DispatchAsync_ShouldRejectInvalidRequests(string request)
        {
            Mock<Func<CompilerParams, CancellationToken, Task<object?>>> handler = MockHandler<CompilerParams, object?>(RpcMethods.ReleaseCompiler, out RpcDispatcher dispatcher);

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);

            AssertReply(reply, """{"jsonrpc":"2.0","id":null,"error":{"code":-32600,"message":"Invalid Request","data":null}}""");
            handler.VerifyNoOtherCalls();
        }

        [TestCase("""{"jsonrpc":"2.0","method":"compiler.release","params":{"compilerHandle":"c1"}}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"compiler.release","params":null}""")]
        public async Task DispatchAsync_ShouldIgnoreNotifications(string request)
        {
            Mock<Func<CompilerParams, CancellationToken, Task<object?>>> handler = MockHandler<CompilerParams, object?>(RpcMethods.ReleaseCompiler, out RpcDispatcher dispatcher);

            byte[]? reply = await dispatcher.DispatchAsync
            (
                Encoding.UTF8.GetBytes(request)
            )
            .ConfigureAwait(false);

            Assert.That(reply, Is.Null);
            handler.VerifyNoOtherCalls();
        }

        [TestCase("""{"jsonrpc":"2.0","id":"1","id":"2","method":"compiler.release"}""")]
        [TestCase("""{"jsonrpc":"2.0","id":"1","method":"compilation.render","params":{"data":{"x":1,"x":2}}}""")]
        public async Task DispatchAsync_ShouldRejectMalformedJson(string request)
        {
            RpcDispatcher dispatcher = new();

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);

            AssertReply(reply, """{"jsonrpc":"2.0","id":null,"error":{"code":-32700,"message":"Parse error","data":null}}""");
        }

        [TestCase("""{"jsonrpc":"2.0","id":"1","method":"x""")]
        [TestCase("""{"jsonrpc":"2.0","id":"1","method":"x","extra":"x""")]
        public async Task DispatchAsync_ShouldRejectInvalidUtf8(string jsonBeforeInvalidByte)
        {
            byte[] request = [.. Encoding.UTF8.GetBytes(jsonBeforeInvalidByte), 0xFF, (byte) '"', (byte) '}'];
            RpcDispatcher dispatcher = new();

            byte[]? reply = await dispatcher.DispatchAsync(request)
                .ConfigureAwait(false);

            AssertReply
            (
                JsonNode.Parse(reply!)!,
                """{"jsonrpc":"2.0","id":null,"error":{"code":-32700,"message":"Parse error","data":null}}"""
            );
        }

        [TestCase("")]
        [TestCase("007")]
        [TestCase("rpc-é")]
        public async Task DispatchAsync_ShouldEchoTheIdForAnUnknownMethod(string id)
        {
            MockHandler<CompilerParams, object?>(RpcMethods.ReleaseCompiler, out RpcDispatcher dispatcher);
            string request = $$$"""{"jsonrpc":"2.0","id":"{{{id}}}","method":"Compiler.release"}""";

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);

            AssertReply(reply, $$$"""{"jsonrpc":"2.0","id":"{{{id}}}","error":{"code":-32601,"message":"Method not found","data":null}}""");
        }

        [Test]
        public async Task DispatchAsync_ShouldContinueAfterAnInvalidJsonFrame()
        {
            const string c_request = """{"jsonrpc":"2.0","id":"2","method":"compiler.release","params":{"compilerHandle":"c"}}""";
            using MemoryStream input = new
            (
                Encoding.ASCII.GetBytes("Content-Length: 1\r\n\r\n{Content-Length: 86\r\n\r\n" + c_request)
            );
            RpcFraming reader = new(input);
            MockHandler<CompilerParams, object?>(RpcMethods.ReleaseCompiler, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new CompilerParams("c"), CancellationToken.None)
                )
                .ReturnsAsync((object?) null);

            byte[]?
                first = await dispatcher.DispatchAsync
                (
                    (await reader.ReadAsync().ConfigureAwait(false))!
                )
                .ConfigureAwait(false),
                next = await dispatcher.DispatchAsync
                (
                    (await reader.ReadAsync().ConfigureAwait(false))!
                )
                .ConfigureAwait(false);

            AssertReply
            (
                JsonNode.Parse(first!)!,
                """{"jsonrpc":"2.0","id":null,"error":{"code":-32700,"message":"Parse error","data":null}}"""
            );
            AssertReply
            (
                JsonNode.Parse(next!)!,
                """{"jsonrpc":"2.0","id":"2","result":null}"""
            );
        }

        [TestCase(-32001, "Unknown handle", TypeArgs = new[] { typeof(UnknownHandleException) })]
        [TestCase(-32603, "Internal error", TypeArgs = new[] { typeof(InvalidOperationException) })]
        [TestCase(-32603, "Internal error", TypeArgs = new[] { typeof(JsonException) })]
        [TestCase(-32603, "Internal error", TypeArgs = new[] { typeof(OperationCanceledException) })]
        public async Task DispatchAsync_ShouldTranslateHandlerFailures<TException>(int code, string message) where TException : Exception, new()
        {
            MockHandler<CompilerParams, object?>(RpcMethods.ReleaseCompiler, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new CompilerParams("gone"), CancellationToken.None)
                )
                .ThrowsAsync
                (
                    new TException()
                );

            JsonNode reply = await DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"a","method":"compiler.release","params":{"compilerHandle":"gone"}}""")
                .ConfigureAwait(false);

            AssertReply(reply, $$$"""{"jsonrpc":"2.0","id":"a","error":{"code":{{{code}}},"message":"{{{message}}}","data":null}}""");
        }

        [Test]
        public async Task DispatchAsync_ShouldCorrelateOverlappingCalls()
        {
            TaskCompletionSource<object?> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Mock<Func<CompilationParams, CancellationToken, Task<object?>>> release = MockHandler<CompilationParams, object?>(RpcMethods.ReleaseCompilation, out RpcDispatcher dispatcher);
            release
                .Setup
                (
                    handler => handler(new CompilationParams("slow"), CancellationToken.None)
                )
                .Returns(pending.Task);
            release
                .Setup
                (
                    handler => handler(new CompilationParams("fast"), CancellationToken.None)
                )
                .ReturnsAsync((object?) null);

            Task<JsonNode> slow = DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"slow","method":"compilation.release","params":{"compilationHandle":"slow"}}""");
            JsonNode fast = await DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"1","method":"compilation.release","params":{"compilationHandle":"fast"}}""")
                .WaitAsync
                (
                    TimeSpan.FromSeconds(5)
                )
                .ConfigureAwait(false);
            pending.SetResult(null);

            AssertReply(fast, """{"jsonrpc":"2.0","id":"1","result":null}""");
            AssertReply
            (
                await slow.ConfigureAwait(false),
                """{"jsonrpc":"2.0","id":"slow","result":null}"""
            );
        }

        [Test]
        public async Task DispatchAsync_ShouldReportHandlerFailureAfterCancellation()
        {
            using CancellationTokenSource cancellation = new();
            MockHandler<CompilerParams, object?>(RpcMethods.ReleaseCompiler, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new CompilerParams("c"), cancellation.Token)
                )
                .Callback(cancellation.Cancel)
                .ThrowsAsync
                (
                    new InvalidOperationException()
                );

            JsonNode reply = await DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"1","method":"compiler.release","params":{"compilerHandle":"c"}}""", cancellation.Token)
                .ConfigureAwait(false);

            Assert.That(cancellation.IsCancellationRequested, Is.True);
            AssertReply(reply, """{"jsonrpc":"2.0","id":"1","error":{"code":-32603,"message":"Internal error","data":null}}""");
        }

        [Test]
        public async Task DispatchAsync_ShouldPropagateHandlerCancellation()
        {
            using CancellationTokenSource cancellation = new();
            OperationCanceledException expected = new(cancellation.Token);
            MockHandler<CompilerParams, object?>(RpcMethods.ReleaseCompiler, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new CompilerParams("c"), cancellation.Token)
                )
                .Callback(cancellation.Cancel)
                .ThrowsAsync(expected);
            byte[] request = """{"jsonrpc":"2.0","id":"1","method":"compiler.release","params":{"compilerHandle":"c"}}"""u8.ToArray();

            OperationCanceledException? error = await Assert
                .CatchAsync<OperationCanceledException>
                (
                    () => dispatcher.DispatchAsync(request, cancellation.Token)
                )
                .ConfigureAwait(false);

            Assert.That(error, Is.SameAs(expected));
        }

        [Test]
        public async Task DispatchAsync_ShouldHonorCancellationBeforeDispatch()
        {
            RpcDispatcher dispatcher = new();
            CancellationToken canceled = new(canceled: true);

            await Assert
                .ThrowsAsync<OperationCanceledException>
                (
                    () => dispatcher.DispatchAsync(ReadOnlyMemory<byte>.Empty, canceled)
                )
                .ConfigureAwait(false);
        }
    }
}
