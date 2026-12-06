/********************************************************************************
* Spinner.cs                                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Pug.Tooling.Cli
{
    /// <summary>Shows progress for one operation and writes its final status when disposed.</summary>
    internal sealed class Spinner : IAsyncDisposable
    {
        private static readonly IReadOnlyList<char> s_frames = ['⠋', '⠙', '⠹', '⠸', '⠼', '⠴', '⠦', '⠧', '⠇', '⠏'];

        private readonly PeriodicTimer? _timer;

        [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "The caller owns the output writer.")]
        private readonly TextWriter _console;

        private readonly string _text;

        private readonly Task _spinnerTask = Task.CompletedTask;

        private async Task RunAsync(PeriodicTimer timer)
        {
            int frame = 0;
            do
            {
                await _console.WriteAsync($"\r{s_frames[frame]} {_text}");
                frame = (frame + 1) % s_frames.Count;
            }
            while (await timer.WaitForNextTickAsync());
        }

        public Spinner(string text, TextWriter console, bool animate)
        {
            _console = console;
            _text = text;

            if (animate)
            {
                _timer = new PeriodicTimer
                (
                    TimeSpan.FromMilliseconds(100)
                );
                _spinnerTask = RunAsync(_timer);
            }
        }

        public const char
            SuccessMarker = '✔',
            FailureMarker = '✖';

        public async ValueTask DisposeAsync()
        {
            _timer?.Dispose();
            await _spinnerTask;
            await _console.WriteLineAsync($"{(_timer is null ? string.Empty : "\r")}{(Success ? SuccessMarker : FailureMarker)} {_text}");
        }

        public bool Success { get; set; }
    }
}
