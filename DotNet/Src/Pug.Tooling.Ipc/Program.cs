/********************************************************************************
* Program.cs                                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.CommandLine;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;

namespace Pug.Tooling.Ipc
{
    using Properties;

    /// <summary>Hosts a single client on a suffix-selected local endpoint.</summary>
    internal sealed class Program(TextWriter stdOut, TextWriter stdErr, RpcDispatcher? dispatcher = null)
    {
        #region Private
        /// <summary>Registers the default handlers against the accepted client's compiler sessions.</summary>
        /// <remarks>The handlers share compiler and compilation handles for one connection. A static dispatcher would share those handles across connections.</remarks>
        private static RpcDispatcher CreateDispatcher()
        {
            CompilerSessions sessions = new();
            return new RpcDispatcher()
                .WithHandler
                (
                    RpcMethods.Ping,
                    static (PingParams _, CancellationToken _) => Task.FromResult("pong")
                )
                .WithHandler
                (
                    RpcMethods.CreateCompiler,
                    (CreateCompilerParams parameters, CancellationToken token) => Task.FromResult
                    (
                        sessions.Create(parameters, token)
                    )
                )
                .WithHandler
                (
                    RpcMethods.CompileFile,
                    (CompileFileParams parameters, CancellationToken token) => Task.FromResult
                    (
                        sessions.CompileFile(parameters, token)
                    )
                )
                .WithHandler<RenderParams, RenderResult>(RpcMethods.Render, sessions.RenderAsync)
                .WithHandler<HandleParams>(RpcMethods.ReleaseHandle, sessions.ReleaseHandle);
        }

        /// <summary>Accepts the owner and serves framed RPC messages until disconnection or cancellation.</summary>
        private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
        {
            while (!pipe.IsConnected)
                try
                {
                    await pipe.WaitForConnectionAsync(cancellationToken);
                }
                // 0x80000000   Failure bit
                // 0x00070000   FACILITY_WIN32
                // 0x000000E8   ERROR_NO_DATA (232)
                // ──────────
                // 0x800700E8   HRESULT
                catch (IOException error) when (OperatingSystem.IsWindows() && error.HResult == unchecked((int) 0x800700E8))
                {
                    // The client connected and disconnected before the wait started.
                    return;
                }
                catch (UnauthorizedAccessException) when (!OperatingSystem.IsWindows())
                {
                    // The Unix peer-credential check can reject a connection after accept.
                }

            RpcDispatcher connectionDispatcher = dispatcher ?? CreateDispatcher();

            // Each reply writes its header and JSON body separately. Without the semaphore, two replies could interleave:
            //   compile header -> ping header -> compile body -> ping body
            // The client would read the ping header as part of the compile body. Hold the semaphore across both writes.
            using SemaphoreSlim writer = new(1, 1);

            // A client can send another request while a handler is pending. Dispatch concurrently so the later reply can finish first.
            await Parallel.ForEachAsync
            (
                new RpcFraming(pipe),
                new ParallelOptions
                {
                    CancellationToken = cancellationToken,
                    MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount)
                },
                async (request, token) =>
                {
                    if (await connectionDispatcher.DispatchAsync(request, token) is not { } reply)
                        return;

                    await writer.WaitAsync(token);
                    try
                    {
                        await RpcFraming.WriteAsync(pipe, reply, token);
                    }
                    finally
                    {
                        writer.Release();
                    }
                }
            );
        }

        /// <summary>Opens the endpoint, serves its owner, and returns the host exit code.</summary>
        [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The host reports setup and connection failures on stderr and returns a failure exit code.")]
        [SuppressMessage("Performance", "CA1863:Use 'CompositeFormat'", Justification = "Each invocation formats at most one failure message, selected in the active UI culture.")]
        private async Task<int> RunHostAsync(string suffix, CancellationToken cancellationToken)
        {
            string
                name = $"pug-{suffix}",
                endpoint = OperatingSystem.IsWindows()
                    ? $@"\\.\pipe\{name}"
                    : Path.Combine(Path.GetTempPath(), name + ".sock");

            bool ready = false;
            try
            {
                await using NamedPipeServerStream pipe = new
                (
                    OperatingSystem.IsWindows() ? name : endpoint,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | PipeOptions.FirstPipeInstance
                );
                if (!OperatingSystem.IsWindows())
                    File.SetUnixFileMode(endpoint, UnixFileMode.UserRead | UnixFileMode.UserWrite);

                await stdOut.WriteLineAsync($"READY {endpoint}", cancellationToken);
                ready = true;
                await ServeAsync(pipe, cancellationToken);
                return 0;
            }
            catch (Exception error)
            {
                string message = ready
                    ? string.Format(stdErr.FormatProvider, Resources.ConnectionFailed, error.Message)
                    : string.Format(stdErr.FormatProvider, Resources.CannotOpenEndpoint, endpoint, error.Message);
                await stdErr.WriteLineAsync(message, CancellationToken.None);
                return 1;
            }
        }
        #endregion

        [ExcludeFromCodeCoverage]
        public static Task<int> Main(string[] args) => new Program(Console.Out, Console.Error)
            .RunAsync(args);

        /// <summary>Serialization settings shared by RPC messages and their exported schema.</summary>
        public static JsonSerializerOptions JsonOptions { get; } = new()
        {
            // Schema export needs a resolver even before the first RPC message is serialized.
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectNullableAnnotations = true,
            Converters = { new JsonStringEnumConverter<DiagnosticSeverity>(JsonNamingPolicy.CamelCase) }
        };

        /// <summary>Exports the wire schema or serves one client on the selected endpoint.</summary>
        public Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
        {
            Argument<string> suffix = new("suffix") { Arity = ArgumentArity.ZeroOrOne, Description = Resources.Help_Suffix };
            Option<string> exportSchema = new("--export-schema") { HelpName = "path", Description = Resources.Help_ExportSchema };
            RootCommand command = new(Resources.Help_Description) { suffix, exportSchema };
            command.Validators.Add
            (
                result =>
                {
                    string? value = result.GetValue(suffix);
                    if (result.GetResult(exportSchema) is not null)
                    {
                        if (value is not null)
                            result.AddError(Resources.SchemaExportWithSuffix);
                    }
                    else if (value is not { Length: > 0 } || !value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
                        result.AddError(Resources.InvalidSuffix);
                }
            );

            // System.CommandLine tracks the action after it first yields. Wait for that handoff before
            // publishing READY so an immediate Ctrl+C waits for endpoint disposal.
            TaskCompletionSource invocationStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            command.SetAction
            (
                async (result, commandToken) =>
                {
                    if (result.GetValue(exportSchema) is { } path)
                    {
                        RpcSchemaExporter.Export(path);
                        return 0;
                    }

                    await invocationStarted.Task;

                    return await RunHostAsync
                    (
                        result.GetRequiredValue(suffix),
                        commandToken
                    );
                }
            );

            Task<int> exit = command.Parse(args).InvokeAsync
            (
                new InvocationConfiguration
                {
                    Output = stdOut,
                    Error = stdErr
                },
                cancellationToken
            );
            invocationStarted.SetResult();
            return exit;
        }
    }
}
