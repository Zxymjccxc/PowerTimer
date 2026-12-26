[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $csc)) { throw '.NET Framework 4.x C# compiler (csc.exe) was not found.' }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$exe = Join-Path $dist 'PowerTimer.Tests.exe'
$args = @(
    '/nologo', '/target:exe', '/platform:anycpu', '/optimize+', '/debug-', '/warn:4',
    ('/out:' + $exe),
    '/reference:System.dll',
    (Join-Path $root 'src\PowerActions.cs'),
    (Join-Path $root 'tests\SelfTest.cs')
)
& $csc @args
if ($LASTEXITCODE -ne 0) { throw ('Test build failed with exit code ' + $LASTEXITCODE) }
& $exe
$code = $LASTEXITCODE
exit $code
