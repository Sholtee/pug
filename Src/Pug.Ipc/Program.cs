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
    using Properties;

    /// <summary>Hosts a single client on a suffix-selected local endpoint.</summary>
    internal sealed class Program(TextWriter stdOut, TextWriter stdErr, RpcDispatcher dispatcher)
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
            // A truncated frame or failed write takes the connection error path in RunHostAsync. Both paths dispose the endpoint.
            while (await framing.ReadAsync(cancellationToken) is { } request)
            {
                if (await dispatcher.DispatchAsync(request, cancellationToken) is { } reply)
                    await RpcFraming.WriteAsync(pipe, reply, cancellationToken);
            }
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

                await stdOut.WriteLineAsync($"READY {endpoint}");
                ready = true;
                await ServeAsync(pipe, cancellationToken);
                return 0;
            }
            catch (Exception error)
            {
                string message = ready
                    ? string.Format(stdErr.FormatProvider, Resources.ConnectionFailed, error.Message)
                    : string.Format(stdErr.FormatProvider, Resources.CannotOpenEndpoint, endpoint, error.Message);
                await stdErr.WriteLineAsync(message);
                return 1;
            }
        }
        #endregion

        public static RpcDispatcher DefaultDispatcher { get; } = new RpcDispatcher()
            .WithHandler
            (
                RpcMethods.Ping,
                static (PingParams _, CancellationToken _) => Task.FromResult("pong")
            );

        [ExcludeFromCodeCoverage]
        public static Task<int> Main(string[] args) => new Program(Console.Out, Console.Error, DefaultDispatcher)
            .RunAsync(args);

        /// <summary>Parses the host arguments and serves one client on the selected endpoint.</summary>
        public Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
        {
            Argument<string> suffix = new("suffix") { Description = Resources.Help_Suffix };
            suffix.Validators.Add
            (
                result =>
                {
                    if
                    (
                        result.GetValueOrDefault<string>() is not { Length: > 0 } value ||
                        !value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')
                    )
                        result.AddError(Resources.InvalidSuffix);
                }
            );

            RootCommand command = new(Resources.Help_Description) { suffix };

            // System.CommandLine tracks the action after it first yields. Wait for that handoff before
            // publishing READY so an immediate Ctrl+C waits for endpoint disposal.
            TaskCompletionSource invocationStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            command.SetAction
            (
                async (result, commandToken) =>
                {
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
