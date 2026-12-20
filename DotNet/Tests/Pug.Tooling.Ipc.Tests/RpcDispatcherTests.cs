/********************************************************************************
* RpcDispatcherTests.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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

namespace Pug.Tooling.Ipc.Tests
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
        [TestCase("""{"jsonrpc":"2.0","id":"\uD800","method":"handle.release"}""")]
        [TestCase("""{"jsonrpc":"\uD800","id":"1","method":"handle.release"}""")]
        [TestCase("""[{"jsonrpc":"2.0","id":"1","method":"handle.release","params":{"handle":1}}]""")]
        [TestCase("""{"id":"1","method":"handle.release"}""")]
        [TestCase("""{"jsonrpc":2,"id":"1","method":"handle.release"}""")]
        [TestCase("""{"jsonrpc":"1.0","id":"1","method":"handle.release"}""")]
        [TestCase("""{"jsonrpc":"2.0","id":"1"}""")]
        [TestCase("""{"jsonrpc":"2.0","method":1,"id":"1"}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"handle.release","id":null}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"handle.release","id":1}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"handle.release","id":true}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"handle.release","id":{}}""")]
        [TestCase("""{"params":42,"method":"handle.release","jsonrpc":"2.0","id":1}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"handle.release","id":1.5}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"handle.release","id":9223372036854775808}""")]
        [TestCase("""{"jsonrpc":"2.0","id":"1","method":"handle.release","params":{"handle":1},"extra":true}""")]
        public async Task DispatchAsync_ShouldRejectInvalidRequests(string request)
        {
            Mock<Func<HandleParams, CancellationToken, Task<object?>>> handler = MockHandler<HandleParams, object?>(RpcMethods.ReleaseHandle, out RpcDispatcher dispatcher);

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);

            AssertReply(reply, $$$"""{"jsonrpc":"2.0","id":null,"error":{"code":{{{RpcErrorCode.InvalidRequest:D}}},"message":"Invalid Request","data":null}}""");
            handler.VerifyNoOtherCalls();
        }

        [TestCase("""{"jsonrpc":"2.0","method":"handle.release","params":{"handle":1}}""")]
        [TestCase("""{"jsonrpc":"2.0","method":"handle.release","params":null}""")]
        public async Task DispatchAsync_ShouldIgnoreNotifications(string request)
        {
            Mock<Func<HandleParams, CancellationToken, Task<object?>>> handler = MockHandler<HandleParams, object?>(RpcMethods.ReleaseHandle, out RpcDispatcher dispatcher);

            byte[]? reply = await dispatcher.DispatchAsync
            (
                Encoding.UTF8.GetBytes(request)
            )
            .ConfigureAwait(false);

            Assert.That(reply, Is.Null);
            handler.VerifyNoOtherCalls();
        }

        [TestCase("""{"jsonrpc":"2.0","id":"1","id":"2","method":"handle.release"}""")]
        [TestCase("""{"jsonrpc":"2.0","id":"1","method":"compilation.render","params":{"data":{"x":1,"x":2}}}""")]
        public async Task DispatchAsync_ShouldRejectMalformedJson(string request)
        {
            RpcDispatcher dispatcher = new();

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);

            AssertReply(reply, $$$"""{"jsonrpc":"2.0","id":null,"error":{"code":{{{RpcErrorCode.ParseError:D}}},"message":"Parse error","data":null}}""");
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
                $$$"""{"jsonrpc":"2.0","id":null,"error":{"code":{{{RpcErrorCode.ParseError:D}}},"message":"Parse error","data":null}}"""
            );
        }

        [TestCase("")]
        [TestCase("007")]
        [TestCase("rpc-é")]
        public async Task DispatchAsync_ShouldEchoTheIdForAnUnknownMethod(string id)
        {
            MockHandler<HandleParams, object?>(RpcMethods.ReleaseHandle, out RpcDispatcher dispatcher);
            string request = $$$"""{"jsonrpc":"2.0","id":"{{{id}}}","method":"Handle.release"}""";

            JsonNode reply = await DispatchAsync(dispatcher, request)
                .ConfigureAwait(false);

            AssertReply(reply, $$$"""{"jsonrpc":"2.0","id":"{{{id}}}","error":{"code":{{{RpcErrorCode.MethodNotFound:D}}},"message":"Method not found","data":null}}""");
        }

        [Test]
        public async Task DispatchAsync_ShouldContinueAfterAnInvalidJsonFrame()
        {
            const string c_request = """{"jsonrpc":"2.0","id":"2","method":"handle.release","params":{"handle":1}}""";
            using MemoryStream input = new
            (
                Encoding.ASCII.GetBytes($"Content-Length: 1\r\n\r\n{{Content-Length: {c_request.Length}\r\n\r\n{c_request}")
            );
            RpcFraming reader = new(input);
            MockHandler<HandleParams, object?>(RpcMethods.ReleaseHandle, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new HandleParams(1), CancellationToken.None)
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
                $$$"""{"jsonrpc":"2.0","id":null,"error":{"code":{{{RpcErrorCode.ParseError:D}}},"message":"Parse error","data":null}}"""
            );
            AssertReply
            (
                JsonNode.Parse(next!)!,
                """{"jsonrpc":"2.0","id":"2","result":null}"""
            );
        }

        [TestCase(RpcErrorCode.UnknownHandle, "Unknown handle", TypeArgs = new[] { typeof(UnknownHandleException) })]
        [TestCase(RpcErrorCode.InternalError, "Internal error", TypeArgs = new[] { typeof(InvalidOperationException) })]
        [TestCase(RpcErrorCode.InternalError, "Internal error", TypeArgs = new[] { typeof(JsonException) })]
        [TestCase(RpcErrorCode.InternalError, "Internal error", TypeArgs = new[] { typeof(OperationCanceledException) })]
        public async Task DispatchAsync_ShouldTranslateHandlerFailures<TException>(RpcErrorCode code, string message) where TException : Exception, new()
        {
            MockHandler<HandleParams, object?>(RpcMethods.ReleaseHandle, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new HandleParams(9), CancellationToken.None)
                )
                .ThrowsAsync
                (
                    new TException()
                );

            JsonNode reply = await DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"a","method":"handle.release","params":{"handle":9}}""")
                .ConfigureAwait(false);

            AssertReply(reply, $$$"""{"jsonrpc":"2.0","id":"a","error":{"code":{{{code:D}}},"message":"{{{message}}}","data":null}}""");
        }

        [Test]
        public async Task DispatchAsync_ShouldCorrelateOverlappingCalls()
        {
            TaskCompletionSource<object?> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Mock<Func<HandleParams, CancellationToken, Task<object?>>> release = MockHandler<HandleParams, object?>(RpcMethods.ReleaseHandle, out RpcDispatcher dispatcher);
            release
                .Setup
                (
                    handler => handler(new HandleParams(1), CancellationToken.None)
                )
                .Returns(pending.Task);
            release
                .Setup
                (
                    handler => handler(new HandleParams(2), CancellationToken.None)
                )
                .ReturnsAsync((object?) null);

            Task<JsonNode> slow = DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"slow","method":"handle.release","params":{"handle":1}}""");
            JsonNode fast = await DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"1","method":"handle.release","params":{"handle":2}}""")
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
            MockHandler<HandleParams, object?>(RpcMethods.ReleaseHandle, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new HandleParams(1), cancellation.Token)
                )
                .Callback(cancellation.Cancel)
                .ThrowsAsync
                (
                    new InvalidOperationException()
                );

            JsonNode reply = await DispatchAsync(dispatcher, """{"jsonrpc":"2.0","id":"1","method":"handle.release","params":{"handle":1}}""", cancellation.Token)
                .ConfigureAwait(false);

            Assert.That(cancellation.IsCancellationRequested, Is.True);
            AssertReply(reply, $$$"""{"jsonrpc":"2.0","id":"1","error":{"code":{{{RpcErrorCode.InternalError:D}}},"message":"Internal error","data":null}}""");
        }

        [Test]
        public async Task DispatchAsync_ShouldPropagateHandlerCancellation()
        {
            using CancellationTokenSource cancellation = new();
            OperationCanceledException expected = new(cancellation.Token);
            MockHandler<HandleParams, object?>(RpcMethods.ReleaseHandle, out RpcDispatcher dispatcher)
                .Setup
                (
                    handler => handler(new HandleParams(1), cancellation.Token)
                )
                .Callback(cancellation.Cancel)
                .ThrowsAsync(expected);
            byte[] request = """{"jsonrpc":"2.0","id":"1","method":"handle.release","params":{"handle":1}}"""u8.ToArray();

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
