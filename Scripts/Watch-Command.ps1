#
# Watch-Command.ps1
#
# Author: Denes Solti
#

#Requires -Version 7.6

param(
  [Parameter(Mandatory, Position = 0)][scriptblock] $Command,
  [ValidateRange(1, 86400)][int] $IdleSeconds = 90
)

$ErrorActionPreference = "Stop"

$startInfo = [Diagnostics.ProcessStartInfo]@{
  FileName = Join-Path $PSHOME $(if ($IsWindows) { "pwsh.exe" } else { "pwsh" })
  WorkingDirectory = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
  UseShellExecute = $false
  CreateNoWindow = $true
  RedirectStandardOutput = $true
  RedirectStandardError = $true
}

foreach ($argument in @("-NoProfile", "-NonInteractive", "-OutputFormat", "Text", "-Command", '$ErrorActionPreference = "Stop"; $LASTEXITCODE = 0; & {' + $Command + "`n" + '}; exit $LASTEXITCODE')) {
  $startInfo.ArgumentList.Add($argument)
}

$exitCode = 124
$process = [Diagnostics.Process]::Start($startInfo)
try {
  Write-Host "Process ID: $($process.Id)"
  $streams = [Collections.Generic.List[object]]::new()
  foreach ($stream in @(
    @{ Input = $process.StandardOutput.BaseStream; Output = [Console]::OpenStandardOutput() },
    @{ Input = $process.StandardError.BaseStream; Output = [Console]::OpenStandardError() }
  )) {
    $stream.Buffer = [byte[]]::new(4096)
    $stream.Read = $stream.Input.ReadAsync($stream.Buffer, 0, $stream.Buffer.Length)
    $streams.Add($stream)
  }

  $idle = [Diagnostics.Stopwatch]::StartNew()

  # Forward stdout and stderr as their reads complete, resetting the idle timer
  # whenever data arrives. Stop when both streams reach EOF or the idle timeout expires.
  # Remove a stream permanently on a zero-byte read (EOF). Otherwise, schedule its
  # next read and move it to the end so WaitAny does not repeatedly favor the same
  # stream when both reads are ready.

  while ($streams.Count) {
    $remaining = [int][Math]::Max(0, $IdleSeconds * 1000 - $idle.ElapsedMilliseconds)
    $index = [Threading.Tasks.Task]::WaitAny([Threading.Tasks.Task[]]$streams.Read, $remaining)
    if ($index -lt 0) { break }

    $stream = $streams[$index]
    $count = $stream.Read.GetAwaiter().GetResult()
    $streams.RemoveAt($index)
    if (!$count) { continue }

    $stream.Output.Write($stream.Buffer, 0, $count)
    $stream.Output.Flush()
    $idle.Restart()
    $stream.Read = $stream.Input.ReadAsync($stream.Buffer, 0, $stream.Buffer.Length)
    $streams.Add($stream)
  }

  $remaining = [int][Math]::Max(0, $IdleSeconds * 1000 - $idle.ElapsedMilliseconds)
  if (!$streams.Count -and $process.WaitForExit($remaining)) { $exitCode = $process.ExitCode }
  else { Write-Warning "No output for $IdleSeconds seconds: $Command" }
} finally {
  if (!$process.HasExited) {
    Write-Host "Terminating process tree rooted at $($process.Id)"
    $process.Kill($true)
    if (!$process.WaitForExit(5000)) { Write-Error "Failed to terminate the process $($process.Id)" }
  }
  $process.Dispose()
}
exit $exitCode
