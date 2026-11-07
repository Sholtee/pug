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

$env:POWERSHELL_TELEMETRY_OPTOUT = 'true'

$reportChildren = {
  param([int] $RootId)
  try {
    $ids = @(Get-Process | ForEach-Object {
      $parent = $null
      try {
        $parent = $_.Parent
        if ($parent -and $parent.Id -eq $RootId) { $_.Id }
      } finally {
        if ($parent) { $parent.Dispose() }
        $_.Dispose()
      }
    })
    [Console]::Out.WriteLine("`nChild process IDs: $($ids -join ', ')")
  } catch { Write-Warning "Could not list child processes: $_" }
}

$startInfo = [Diagnostics.ProcessStartInfo]@{
  FileName = Join-Path $PSHOME $(if ($IsWindows) { "pwsh.exe" } else { "pwsh" })
  WorkingDirectory = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
  UseShellExecute = $false
  CreateNoWindow = $true
  RedirectStandardOutput = $true
  RedirectStandardError = $true
}

# Report while the wrapper is still alive, before its descendants can lose their parent.
$commandText = '$ErrorActionPreference = "Stop"; $LASTEXITCODE = 0; try { & {' + $Command + "`n" + '}; exit $LASTEXITCODE } finally { & {' + $reportChildren + '} $PID }'
foreach ($argument in @("-NoProfile", "-NonInteractive", "-OutputFormat", "Text", "-Command", $commandText)) {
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

  while ($streams.Count) {
    $remaining = [int][Math]::Max(0, $IdleSeconds * 1000 - $idle.ElapsedMilliseconds)
    $index = [Threading.Tasks.Task]::WaitAny([Threading.Tasks.Task[]]$streams.Read, $remaining)
    if ($index -lt 0) { break }

    $stream = $streams[$index]
    $count = $stream.Read.GetAwaiter().GetResult()
    # Leave the stream removed when a zero-byte read indicates EOF.
    $streams.RemoveAt($index)
    if (!$count) { continue }

    # Forward completed reads to their original stream and reset the idle timer.
    $stream.Output.Write($stream.Buffer, 0, $count)
    $stream.Output.Flush()
    $idle.Restart()

    # Schedule the next read at the end so WaitAny does not repeatedly favor
    # the same stream when both reads are ready.
    $stream.Read = $stream.Input.ReadAsync($stream.Buffer, 0, $stream.Buffer.Length)
    $streams.Add($stream)
  }

  $remaining = [int][Math]::Max(0, $IdleSeconds * 1000 - $idle.ElapsedMilliseconds)
  if ($process.HasExited -or (!$streams.Count -and $process.WaitForExit($remaining))) { $exitCode = $process.ExitCode }
  else { Write-Warning "No output for $IdleSeconds seconds: $Command" }
} finally {
  try {
    if (!$process.HasExited) {
      Write-Host "Terminating process tree rooted at $($process.Id)"
      & $reportChildren $process.Id
      $process.Kill($true)
      if (!$process.WaitForExit(5000)) { Write-Error "Failed to terminate the process $($process.Id)" }
    }
  } finally {
    $process.Dispose()
  }
}
exit $exitCode
