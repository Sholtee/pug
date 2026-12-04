/********************************************************************************
* Program.cs                                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.CommandLine;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Pug.Ipc
{
    /// <summary>Hosts a single client on a suffix-selected local endpoint.</summary>
    internal class Program(string suffix, TextWriter stdOut, TextWriter stdErr, RpcDispatcher dispatcher)
    {
        #region Private
        /// <summary>Accepts the owner and serves framed RPC messages until disconnection or cancellation.</summary>
        private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
        {
            while (!pipe.IsConnected)
            {
                try
                {
                    await pipe.WaitForConnectionAsync(cancellationToken);
                }
                catch (UnauthorizedAccessException) when (!OperatingSystem.IsWindows())
                {
                    // The Unix peer-credential check can reject a connection after accept.
                }
            }

            RpcFraming framing = new(pipe);

            // Client disconnect is the shutdown signal. EOF between frames returns null and ends this loop.
            // A truncated frame or failed write takes the error path in RunAsync. Both paths dispose the endpoint.
            while (await framing.ReadAsync(cancellationToken) is { } request)
            {
                if (await dispatcher.DispatchAsync(request, cancellationToken) is { } reply)
                    await RpcFraming.WriteAsync(pipe, reply, cancellationToken);
            }
        }

        /// <summary>Opens and announces the endpoint, or reports a startup error and returns null.</summary>
        [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A failure at any stage of endpoint setup must release any opened pipe and identify the endpoint on stderr.")]
        private NamedPipeServerStream? CreatePipe()
        {
            string
                name = $"pug-{suffix}",
                endpoint = OperatingSystem.IsWindows()
                    ? $@"\\.\pipe\{name}"
                    : Path.Combine(Path.GetTempPath(), name + ".sock");

            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = new
                (
                    OperatingSystem.IsWindows() ? name : endpoint,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | PipeOptions.FirstPipeInstance
                );
                if (!OperatingSystem.IsWindows())
                    File.SetUnixFileMode(endpoint, UnixFileMode.UserRead | UnixFileMode.UserWrite);

                stdOut.WriteLine($"READY {endpoint}");
                return pipe;
            }
            catch (Exception error)
            {
                pipe?.Dispose();
                stdErr.WriteLine($"Cannot open IPC endpoint '{endpoint}' (in use or unavailable): {error.Message}");
                return null;
            }
        }
        #endregion

        public static RpcDispatcher DefaultDispatcher { get; } = new RpcDispatcher()
            .WithHandler
            (
                RpcMethods.Ping,
                static (PingParams _, CancellationToken _) => Task.FromResult("pong")
            );

        /// <summary>Serves a single connection and returns the host exit code.</summary>
        [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "We want to report all failures, including cancellation")]
        public async Task<int> RunAsync(CancellationToken cancellationToken)
        {
            using NamedPipeServerStream? pipe = CreatePipe();
            if (pipe is null)
                return 1;

            try
            {
                await ServeAsync(pipe, cancellationToken);
            }
            catch (Exception error)
            {
                await stdErr.WriteLineAsync($"IPC connection failed: {error.Message}");
                return 1;
            }

            return 0;
        }

        public static Task<int> Main(string[] args)
        {
            Argument<string> suffix = new("suffix") { Description = "Unique suffix for the local IPC endpoint." };
            suffix.Validators.Add
            (
                result =>
                {
                    if
                    (
                        result.GetValueOrDefault<string>() is not { Length: > 0 } value ||
                        !value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')
                    )
                        result.AddError("The suffix must contain only ASCII letters, digits, '-', '_' or '.'.");
                }
            );

            RootCommand command = new("Host a local Pug IPC connection.") { suffix };

            // System.CommandLine tracks the action after it first yields. Wait for that handoff before
            // publishing READY so an immediate Ctrl+C waits for endpoint disposal.
            TaskCompletionSource invocationStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            command.SetAction
            (
                async (result, cancellationToken) =>
                {
                    await invocationStarted.Task;

                    Program program = new
                    (
                        result.GetRequiredValue(suffix),
                        Console.Out,
                        Console.Error,
                        DefaultDispatcher
                    );

                    return await program.RunAsync(cancellationToken);
                }
            );
            Task<int> exit = command
                .Parse(args)
                .InvokeAsync();
            invocationStarted.SetResult();
            return exit;
        }
    }
}
