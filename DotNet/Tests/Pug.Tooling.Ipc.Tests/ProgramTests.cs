/********************************************************************************
* ProgramTests.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tooling.Ipc.Tests
{
    using Properties;

    [TestFixture]
    [CancelAfter(30_000)]
    internal sealed partial class ProgramTests
    {
        #region Private
        private static readonly string[] s_workerIds = ["one", "two", "three", "four", "five", "six"];

        private static readonly JsonSerializerOptions s_jsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            RespectNullableAnnotations = true,
            Converters = { new JsonStringEnumConverter<DiagnosticSeverity>(JsonNamingPolicy.CamelCase) }
        };

        private readonly List<Task<int>> _hosts = [];

        private CancellationTokenSource _stop = null!;

        private sealed record RpcError([property: JsonRequired] RpcErrorCode Code);

        private readonly record struct RpcReply
        (
            [property: JsonRequired] string Id,
            [property: JsonPropertyName("jsonrpc"), JsonRequired] string JsonRpc,
            JsonElement Result
        )
        {
            [DisallowNull]
            public RpcError? Error { get; init; }
        }

        private static CancellationToken Deadline => TestContext.CurrentContext.CancellationToken;

        private static string Endpoint(string suffix) => OperatingSystem.IsWindows()
            ? $@"\\.\pipe\pug-{suffix}"
            : Path.Combine
            (
                Path.GetTempPath(),
                $"pug-{suffix}.sock"
            );

        private static NamedPipeClientStream Client(string endpoint) => new
        (
            ".",
            OperatingSystem.IsWindows() ? Path.GetFileName(endpoint) : endpoint,
            PipeDirection.InOut,
            PipeOptions.Asynchronous
        );

        private static ValueTask WriteRequestAsync(NamedPipeClientStream client, string method, string? id = null, object? parameters = null) => RpcFraming.WriteAsync
        (
            client,
            JsonSerializer.SerializeToUtf8Bytes
            (
                new
                {
                    jsonrpc = "2.0",
                    method,
                    id,
                    @params = parameters
                },
                s_jsonOptions
            ),
            Deadline
        );

        private static async Task<TResult> SendRequestAsync<TResult>
        (
            NamedPipeClientStream client,
            RpcFraming framing,
            string method,
            string id,
            object parameters
        )
        {
            RpcReply reply = await SendRequestAsync(client, framing, method, id, parameters).ConfigureAwait(false);
            return reply.Result.Deserialize<TResult>(s_jsonOptions)!;
        }

        private static async Task<RpcReply> SendRequestAsync
        (
            NamedPipeClientStream client,
            RpcFraming framing,
            string method,
            string id,
            object parameters
        )
        {
            await WriteRequestAsync(client, method, id, parameters).ConfigureAwait(false);
            RpcReply reply = await ReadReplyAsync(framing).ConfigureAwait(false);
            Assert.That(reply.Id, Is.EqualTo(id));
            return reply;
        }

        private static async Task<RpcReply> ReadReplyAsync(RpcFraming framing)
        {
            byte[]? body = await framing.ReadAsync(Deadline).ConfigureAwait(false);
            Assert.That(body, Is.Not.Null);

            RpcReply reply = JsonSerializer.Deserialize<RpcReply>(body, s_jsonOptions);
            Assert.That(reply.JsonRpc, Is.EqualTo("2.0"));
            Assert.That(reply.Error is not null, Is.EqualTo(reply.Result.ValueKind == JsonValueKind.Undefined));
            return reply;
        }

        private static async Task<Dictionary<string, TResult>> SendConcurrentRequestsAsync<TResult>
        (
            NamedPipeClientStream client,
            RpcFraming framing,
            string method,
            Func<string, object> parameters,
            Func<RpcReply, TResult>? readResult = null
        )
        {
            readResult ??= reply => reply.Result.Deserialize<TResult>(s_jsonOptions)!;
            CancellationToken deadline = Deadline;
            using Barrier start = new(s_workerIds.Length);
            using SemaphoreSlim writer = new(1, 1);
            List<Task> writes = [];
            foreach (string id in s_workerIds)
                writes.Add
                (
                    Task.Factory.StartNew
                    (
                        () => WriteAsync(id),
                        deadline,
                        TaskCreationOptions.LongRunning,
                        TaskScheduler.Default
                    )
                    .Unwrap()
                );

            await Task.WhenAll(writes).ConfigureAwait(false);
            Dictionary<string, TResult> replies = new(StringComparer.Ordinal);
            for (int i = 0; i < writes.Count; i++)
            {
                RpcReply reply = await ReadReplyAsync(framing).ConfigureAwait(false);
                replies.Add
                (
                    reply.Id,
                    readResult(reply)
                );
            }
            Assert.That(replies.Keys, Is.EquivalentTo(s_workerIds));
            return replies;

            async Task WriteAsync(string id)
            {
                start.SignalAndWait(deadline);
                // Keep each frame's header and body together. Requests can overlap once written.
                await writer.WaitAsync(deadline).ConfigureAwait(false);
                try
                {
                    await WriteRequestAsync
                    (
                        client,
                        method,
                        id,
                        parameters(id)
                    )
                    .ConfigureAwait(false);
                }
                finally
                {
                    writer.Release();
                }
            }
        }

        private static async Task AssertPingAsync(NamedPipeClientStream client, RpcFraming framing, string id)
        {
            string result = await SendRequestAsync<string>
            (
                client,
                framing,
                RpcMethods.Ping,
                id,
                new PingParams()
            )
            .ConfigureAwait(false);

            Assert.That(result, Is.EqualTo("pong"));
        }

        /// <summary>A request following a notification must receive the first response on the connection.</summary>
        private static async Task AssertServingAsync(string endpoint)
        {
            using NamedPipeClientStream client = Client(endpoint);
            await client.ConnectAsync(Deadline).ConfigureAwait(false);
            await WriteRequestAsync(client, RpcMethods.Ping).ConfigureAwait(false);
            await AssertPingAsync
            (
                client,
                new RpcFraming(client),
                "ping-id"
            )
            .ConfigureAwait(false);
        }

        private async Task<NamedPipeClientStream> ConnectAsync()
        {
            (_, string endpoint) = await StartReadyAsync().ConfigureAwait(false);
            NamedPipeClientStream client = Client(endpoint);
            try
            {
                await client.ConnectAsync(Deadline).ConfigureAwait(false);
                return client;
            }
            catch
            {
                await client.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        private async Task<(Task<int> Exit, string Endpoint)> StartReadyAsync(TextWriter? error = null, RpcDispatcher? dispatcher = null, string? suffix = null, Task? readyWrite = null)
        {
            suffix ??= $"test-_.{Guid.NewGuid():N}";
            TaskCompletionSource<string> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Mock<TextWriter> output = new(MockBehavior.Strict);
            output
                .Setup
                (
                    writer => writer.WriteLineAsync(It.IsAny<ReadOnlyMemory<char>>(), It.IsAny<CancellationToken>())
                )
                .Callback<ReadOnlyMemory<char>, CancellationToken>((line, _) => ready.SetResult(line.ToString()))
                .Returns(readyWrite ?? Task.CompletedTask);

            Program program = new(output.Object, error ?? TextWriter.Null, dispatcher);
            Task<int> exit = program.RunAsync
            (
                [suffix],
                _stop.Token
            );
            _hosts.Add(exit);

            string endpoint = Endpoint(suffix);
            Assert.That(await ready.Task.WaitAsync(Deadline).ConfigureAwait(false), Is.EqualTo($"READY {endpoint}"));
            return (exit.WaitAsync(Deadline), endpoint);
        }
        #endregion

        [SetUp]
        public void SetUp() => _stop = CancellationTokenSource.CreateLinkedTokenSource(Deadline);

        [TearDown]
        public async Task StopHosts()
        {
            using (_stop)
            {
                await _stop.CancelAsync().ConfigureAwait(false);
                try
                {
                    await Task
                        .WhenAll(_hosts)
                        .WaitAsync
                        (
                            TimeSpan.FromSeconds(5)
                        )
                        .ConfigureAwait(false);
                }
                finally
                {
                    _hosts.Clear();
                }
            }
        }

        [TestCase]
        [TestCase("")]
        [TestCase("a/b")]
        [TestCase("é")]
        [TestCase("one", "two")]
        [TestCase("--export-schema")]
        public async Task RunAsync_ShouldRejectInvalidArguments(params string[] arguments)
        {
            using StringWriter error = new(CultureInfo.InvariantCulture);
            Program program = new(TextWriter.Null, error);
            int exitCode = await program
                .RunAsync(arguments, Deadline)
                .WaitAsync(Deadline)
                .ConfigureAwait(false);
            Assert.That(exitCode, Is.Not.Zero);
            Assert.That(error.ToString(), Is.Not.Empty);
        }

        [Test]
        public async Task RunAsync_ShouldReportAnOccupiedEndpoint()
        {
            string suffix = $"test-{Guid.NewGuid():N}";
            (_, string endpoint) = await StartReadyAsync(suffix: suffix).ConfigureAwait(false);
            using StringWriter error = new(CultureInfo.InvariantCulture);
            Program second = new(TextWriter.Null, error);
            int exitCode = await second
                .RunAsync
                (
                    [suffix],
                    Deadline
                )
                .ConfigureAwait(false);

            Assert.That(exitCode, Is.EqualTo(1));
            string expectedPrefix = string.Format(error.FormatProvider, Resources.CannotOpenEndpoint, endpoint, string.Empty);
            Assert.That(error.ToString(), Does.StartWith(expectedPrefix));
        }

        [Test]
        public async Task RunAsync_ShouldExportSchemaWithoutStartingTheHost()
        {
            string path = Path.Combine
            (
                TestContext.CurrentContext.TestDirectory,
                $"wire schema {Guid.NewGuid():N}.json"
            );
            using StringWriter output = new(CultureInfo.InvariantCulture);
            Program program = new(output, TextWriter.Null);
            try
            {
                int exitCode = await program
                    .RunAsync(["--export-schema", path], Deadline)
                    .ConfigureAwait(false);
                using JsonDocument schema = JsonDocument.Parse
                (
                    await File.ReadAllTextAsync(path, Deadline)
                        .ConfigureAwait(false)
                );
                Assert.Multiple
                (
                    () =>
                    {
                        Assert.That(exitCode, Is.Zero);
                        Assert.That(output.ToString(), Is.Empty);

                        JsonElement definitions = schema.RootElement.GetProperty("$defs");
                        Assert.That(schema.RootElement.GetProperty("properties").TryGetProperty("ping", out _), Is.True);
                        Assert.That(definitions.TryGetProperty("RpcRequest", out _), Is.True);
                        Assert.That(definitions.TryGetProperty("RpcReply", out _), Is.True);
                    }
                );
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public async Task RunAsync_ShouldRejectAnEndpointSuffixDuringExport()
        {
            using StringWriter error = new(CultureInfo.InvariantCulture);
            Program program = new(TextWriter.Null, error);
            int exitCode = await program
                .RunAsync(["suffix", "--export-schema", "."], Deadline)
                .ConfigureAwait(false);
            Assert.That(exitCode, Is.Not.Zero);
            Assert.That(error.ToString(), Does.Contain(Resources.SchemaExportWithSuffix));
        }

        [Test]
        public async Task RunAsync_ShouldWriteHelpToOutput()
        {
            using StringWriter output = new(CultureInfo.InvariantCulture);
            Program program = new(output, TextWriter.Null);
            int exitCode = await program
                .RunAsync
                (
                    ["--help"],
                    Deadline
                )
                .ConfigureAwait(false);

            Assert.That(exitCode, Is.Zero);
            Assert.That(output.ToString(), Does.Contain(Resources.Help_Description));
            Assert.That(output.ToString(), Does.Contain(Resources.Help_Suffix));
            Assert.That(output.ToString(), Does.Contain("--export-schema"));
        }

        [Test]
        public async Task RunAsync_ShouldServeSuccessiveRequestsOnTheSameConnection()
        {
            (Task<int> exit, string endpoint) = await StartReadyAsync().ConfigureAwait(false);
            using NamedPipeClientStream client = Client(endpoint);
            await client.ConnectAsync(Deadline).ConfigureAwait(false);
            RpcFraming framing = new(client);

            await AssertPingAsync(client, framing, "first").ConfigureAwait(false);
            await AssertPingAsync(client, framing, "second").ConfigureAwait(false);
            Assert.That(exit.IsCompleted, Is.False);
        }

        [Test]
        public async Task RunAsync_ShouldExitWhenTheClientDisconnects()
        {
            (Task<int> exit, string endpoint) = await StartReadyAsync().ConfigureAwait(false);
            using (NamedPipeClientStream client = Client(endpoint))
            {
                await client.ConnectAsync(Deadline).ConfigureAwait(false);
                Assert.That(exit.IsCompleted, Is.False);
            }

            Assert.That(await exit.ConfigureAwait(false), Is.Zero);
        }

        [Test]
        public async Task RunAsync_ShouldExitCleanlyWhenTheClientDisconnectsDuringTheReadyWrite()
        {
            // The client can see READY and close the pipe before the host's write completes.
            TaskCompletionSource readyWrite = new(TaskCreationOptions.RunContinuationsAsynchronously);
            (Task<int> exit, string endpoint) = await StartReadyAsync(readyWrite: readyWrite.Task).ConfigureAwait(false);
            try
            {
                using NamedPipeClientStream client = Client(endpoint);
                await client.ConnectAsync(Deadline).ConfigureAwait(false);
            }
            finally
            {
                readyWrite.SetResult();
            }

            Assert.That(await exit.ConfigureAwait(false), Is.Zero);
        }

        [Test]
        public async Task RunAsync_ShouldReportCancellationWhileWaitingForAClient()
        {
            using StringWriter error = new(CultureInfo.InvariantCulture);
            (Task<int> exit, _) = await StartReadyAsync(error).ConfigureAwait(false);

            await _stop.CancelAsync().ConfigureAwait(false);

            Assert.That(await exit.ConfigureAwait(false), Is.EqualTo(1));
            string expectedPrefix = string.Format(error.FormatProvider, Resources.ConnectionFailed, string.Empty);
            Assert.That(error.ToString(), Does.StartWith(expectedPrefix));
        }

        [Test]
        public async Task Disconnect_ShouldLeaveOtherSuffixServing()
        {
            (Task<int> first, string firstEndpoint) = await StartReadyAsync().ConfigureAwait(false);
            (Task<int> second, string secondEndpoint) = await StartReadyAsync().ConfigureAwait(false);

            await AssertServingAsync(firstEndpoint).ConfigureAwait(false);
            Assert.That(await first.ConfigureAwait(false), Is.Zero);

            await AssertServingAsync(secondEndpoint).ConfigureAwait(false);
            Assert.That(await second.ConfigureAwait(false), Is.Zero);
        }

        [Test]
        public async Task InvalidFrame_ShouldTerminateTheConnectionWithAnError()
        {
            using StringWriter error = new(CultureInfo.InvariantCulture);
            (Task<int> exit, string endpoint) = await StartReadyAsync(error).ConfigureAwait(false);
            using NamedPipeClientStream client = Client(endpoint);
            await client.ConnectAsync(Deadline).ConfigureAwait(false);
            await client.WriteAsync
            (
                "Content-Length: invalid\r\n\r\n"u8.ToArray(),
                Deadline
            ).ConfigureAwait(false);

            Assert.That(await exit.ConfigureAwait(false), Is.Not.Zero);
            Assert.That(error.ToString(), Is.Not.Empty);
        }

        [Test]
        [Platform(Exclude = "Win")]
        [UnsupportedOSPlatform("windows")]
        public async Task Startup_ShouldLimitUnixSocketPermissionsToItsOwner()
        {
            (Task<int> exit, string endpoint) = await StartReadyAsync().ConfigureAwait(false);
            Assert.That(File.GetUnixFileMode(endpoint), Is.EqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite));

            using (NamedPipeClientStream client = Client(endpoint))
                await client.ConnectAsync(Deadline).ConfigureAwait(false);

            Assert.That(await exit.ConfigureAwait(false), Is.Zero);
            Assert.That(File.Exists(endpoint), Is.False);
        }
    }
}
