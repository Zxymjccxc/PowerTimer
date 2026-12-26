[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$failures = New-Object 'System.Collections.Generic.List[string]'
$passed = 0
$scriptPath = $MyInvocation.MyCommand.Path
$binaryExt = @('.exe', '.png', '.ico', '.zip', '.dll', '.pdb')
$textExt = @('.cs', '.ps1', '.md', '.txt', '.xml', '.manifest', '.json', '.csproj', '.sln', '.yml', '.yaml')

function Add-Pass([string]$message) { $script:passed++; Write-Host ('[PASS] ' + $message) }
function Add-Fail([string]$message) { $script:failures.Add($message); Write-Host ('[FAIL] ' + $message) }

Write-Host 'PowerTimer privacy & repository audit'
Write-Host ('Root: ' + $root)
Write-Host ''

# 1. Collect repository files (exclude VCS metadata, audit output logs, test binaries).
$allFiles = @(Get-ChildItem -LiteralPath $root -Recurse -File -Force | Where-Object {
    $_.FullName -notmatch '\\\.git\\' -and
    $_.FullName -notmatch '\\.bootstrap\\' -and
    $_.FullName -ne $scriptPath -and
    -not ($_.FullName -match '\\dist\\' -and $_.Name -ne 'PowerTimer.exe')
})
$textFiles = @($allFiles | Where-Object { $binaryExt -notcontains $_.Extension.ToLowerInvariant() -or $_.Name -eq '.gitignore' })
$repoFiles = @($allFiles | Where-Object { $binaryExt -notcontains $_.Extension.ToLowerInvariant() -or $_.Extension.ToLowerInvariant() -eq '.exe' -or $_.Extension.ToLowerInvariant() -eq '.ico' -or $_.Extension.ToLowerInvariant() -eq '.png' })

# 2. Suspicious filenames.
$suspicious = @($allFiles | Where-Object {
    $_.Name -match '^(\.env|\.npmrc|\.pypirc|id_rsa|id_ed25519|credentials|secrets?)' -or
    $_.Extension.ToLowerInvariant() -in @('.pem', '.key', '.pfx', '.p12', '.jks', '.kdbx')
})
if ($suspicious.Count -eq 0) { Add-Pass 'No credential-like files (.env, keys, certificates, secrets) in the repository' }
else { Add-Fail ('Suspicious files: ' + (($suspicious | ForEach-Object { $_.Name }) -join ', ')) }

# 3. Network / telemetry APIs in C# sources.
$codeFiles = @($allFiles | Where-Object { $_.Extension.ToLowerInvariant() -eq '.cs' })
$networkRegex = '\b(HttpClient|WebClient|WebRequest|HttpWebRequest|FtpWebRequest|Socket|TcpClient|TcpListener|UdpClient|NetworkStream|SmtpClient|NamedPipeClientStream|Ping|Dns)\b|System\.Net\b|\bhttps?://'
$networkHits = New-Object 'System.Collections.Generic.List[string]'
foreach ($file in $codeFiles) {
    $text = [System.IO.File]::ReadAllText($file.FullName, [System.Text.Encoding]::UTF8)
    foreach ($m in [regex]::Matches($text, $networkRegex)) {
        $networkHits.Add($file.Name + ': ' + $m.Value)
    }
}
if ($networkHits.Count -eq 0) { Add-Pass ('No network or telemetry APIs in ' + $codeFiles.Count + ' C# source files') }
else { Add-Fail ('Network-like API references: ' + ($networkHits -join '; ')) }

# 4. Only intended child process is shutdown.exe.
$processHits = New-Object 'System.Collections.Generic.List[string]'
foreach ($file in $codeFiles) {
    $text = [System.IO.File]::ReadAllText($file.FullName, [System.Text.Encoding]::UTF8)
    foreach ($m in [regex]::Matches($text, 'psi\.FileName\s*=\s*"([^"]+)"')) { $processHits.Add($m.Groups[1].Value) }
}
$unexpected = @($processHits | Where-Object { $_ -ne 'shutdown.exe' })
if ($unexpected.Count -eq 0 -and $processHits.Count -ge 1) { Add-Pass 'Only external command launched is shutdown.exe' }
else { Add-Fail ('Unexpected process launches: ' + ($unexpected -join ', ')) }

# 5. Text PII / secret scan.
$patterns = @(
    @{ Name = 'GitHub token'; Regex = 'gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}' },
    @{ Name = 'AWS access key'; Regex = 'AKIA[0-9A-Z]{16}' },
    @{ Name = 'Private key block'; Regex = '-----BEGIN [A-Z ]*PRIVATE KEY-----' },
    @{ Name = 'Email address'; Regex = '[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}' },
    @{ Name = 'Windows user profile path'; Regex = '(?i)[A-Z]:\\Users\\[^\\\s]+' },
    @{ Name = 'POSIX user profile path'; Regex = '(?i)/Users/[^/\s]+|/home/[^/\s]+' }
)
$piiHits = New-Object 'System.Collections.Generic.List[string]'
foreach ($file in $textFiles) {
    $text = ''
    try { $text = [System.IO.File]::ReadAllText($file.FullName, [System.Text.Encoding]::UTF8) } catch { continue }
    foreach ($p in $patterns) {
        if ([regex]::IsMatch($text, $p.Regex)) {
            $piiHits.Add($file.Name + ' [' + $p.Name + ']')
        }
    }
}
if ($piiHits.Count -eq 0) { Add-Pass ('No tokens, private keys, emails or local user paths in ' + $textFiles.Count + ' text files') }
else { Add-Fail ('Potential PII/secrets: ' + (($piiHits | Select-Object -Unique) -join '; ')) }

# 6. Manifest requests least privilege.
$manifest = Join-Path $root 'src\app.manifest'
if (Test-Path -LiteralPath $manifest) {
    $manifestText = [System.IO.File]::ReadAllText($manifest, [System.Text.Encoding]::UTF8)
    if ($manifestText -match 'level="asInvoker"' -and $manifestText -notmatch 'requireAdministrator|highestAvailable') {
        Add-Pass 'Application manifest requests asInvoker (no elevation)'
    } else { Add-Fail 'Manifest does not request asInvoker cleanly' }
} else { Add-Fail 'src\app.manifest is missing' }

# 7. Executable presence, size and embedded string audit.
$exe = Join-Path $root 'dist\PowerTimer.exe'
if (-not (Test-Path -LiteralPath $exe)) {
    Add-Fail 'dist\PowerTimer.exe is missing'
} else {
    $exeInfo = Get-Item -LiteralPath $exe
    Add-Pass ('Executable present: ' + $exeInfo.Length + ' bytes, version ' + $exeInfo.VersionInfo.FileVersion)
    if ($exeInfo.Length -gt 500KB) { Add-Fail 'Executable is unexpectedly large (>500 KB)' }
    $bytes = [System.IO.File]::ReadAllBytes($exe)
    $ascii = [System.Text.Encoding]::ASCII.GetString($bytes)
    $unicode = [System.Text.Encoding]::Unicode.GetString($bytes)
    $binaryText = $ascii + "`n" + $unicode
    $binaryHits = New-Object 'System.Collections.Generic.List[string]'
    if ($env:USERNAME -and $binaryText.IndexOf($env:USERNAME, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) { $binaryHits.Add('local username') }
    if ($binaryText -match '(?i)[A-Z]:\\Users\\') { $binaryHits.Add('user profile path') }
    $guid = Split-Path -Leaf $root
    if ($guid -and $binaryText.IndexOf($guid, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) { $binaryHits.Add('workspace path fragment') }
    if ($binaryText -match 'github_pat_|gh[pousr]_[A-Za-z0-9]{20,}|BEGIN [A-Z ]*PRIVATE KEY|AKIA[0-9A-Z]{16}') { $binaryHits.Add('token pattern') }
    $allowedNamespace = 'http://schemas.microsoft.com/SMI/2005/WindowsSettings'
    $urlPattern = '(?i)https?://[^\s"''<>\x00-\x1f\x7f]+'
    $urls = New-Object 'System.Collections.Generic.List[string]'
    foreach ($part in @($ascii, $unicode)) {
        foreach ($m in [regex]::Matches($part, $urlPattern)) { $urls.Add($m.Value) }
    }
    $uniqueUrls = @($urls | Select-Object -Unique)
    $unexpectedUrls = @($uniqueUrls | Where-Object { $_ -ne $allowedNamespace })
    if ($unexpectedUrls.Count -gt 0) { $binaryHits.Add('unexpected embedded URL: ' + ($unexpectedUrls -join ', ')) }
    elseif ($uniqueUrls.Count -gt 0) { Write-Host ('[INFO] Only embedded URL is the DPI manifest XML namespace: ' + ($uniqueUrls -join ', ')) }
    if ($binaryHits.Count -eq 0) { Add-Pass 'Binary contains no local username, workspace path, token patterns or network URLs' }
    else { Add-Fail ('Binary string audit hit: ' + (($binaryHits | Select-Object -Unique) -join ', ')) }

    $sig = Get-AuthenticodeSignature -LiteralPath $exe
    Write-Host ('[INFO] Authenticode: ' + $sig.Status + ' (self-built binary is expected to be unsigned)')
}

# 8. Inventory overview.
$sourceCount = @($allFiles | Where-Object { $_.Extension.ToLowerInvariant() -eq '.cs' -and $_.FullName -match '\\src\\' }).Count
$docCount = @($allFiles | Where-Object { $_.Extension.ToLowerInvariant() -eq '.md' }).Count
$imageCount = @($allFiles | Where-Object { $_.Extension.ToLowerInvariant() -in @('.png', '.ico') }).Count
Add-Pass ('Inventory: ' + $sourceCount + ' source files, ' + $docCount + ' docs, ' + $imageCount + ' image/icon files, 1 executable')

Write-Host ''
if ($failures.Count -eq 0) {
    Write-Host ('AUDIT PASSED: ' + $passed + ' checks, 0 failures.')
    exit 0
} else {
    Write-Host ('AUDIT FAILED: ' + $failures.Count + ' failure(s).')
    exit 1
}
