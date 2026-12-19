#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidatePattern('^v[0-9]+\.[0-9]+\.[0-9]+$')][string]$Tag,
    [switch]$Staged
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (!$IsWindows) { throw 'Run on Windows x64 with .NET Framework 4.8.' }

function Invoke-ManagerTest([string[]]$Options) {
    Write-Host "Testing $Options"
    $process = Start-Process -FilePath .\bin\WE-Lite.exe -ArgumentList $Options -PassThru -WindowStyle Hidden
    if (!$process.WaitForExit(90000)) {
        $process.Kill()
        throw "Timeout. Inspect local test results under $PWD"
    }
    if ($process.ExitCode -ne 0) { throw "Test failed. Inspect local logs under $PWD" }
}

Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $tree = if ($Staged) { git write-tree } else { git rev-parse HEAD }
    if ($LASTEXITCODE -or $tree -notmatch '^[0-9a-f]{40}$') { throw 'Git snapshot unavailable' }
    $links = git ls-tree -r $tree | Select-String '^(120000|160000) '
    if ($LASTEXITCODE -or $links) { throw 'Expected plain tracked files only' }
    $scratch = Join-Path $PWD ('bin/ci-' + [guid]::NewGuid().ToString('N').Substring(0,8))
    $stage = Join-Path $scratch 'src'
    $out = Join-Path $scratch 'release'
    New-Item -ItemType Directory -Path $out | Out-Null
    $source = Join-Path $scratch 'source.zip'
    git archive --format=zip "--output=$source" $tree
    if ($LASTEXITCODE) { throw 'git archive failed' }
    [IO.Compression.ZipFile]::ExtractToDirectory($source, $stage)
    Set-Location -LiteralPath $stage
    ./build.ps1
    $binary = Get-Item bin/WE-Lite.exe
    $version = $binary.VersionInfo.FileVersion
    if ($version -notmatch '^([0-9]+\.[0-9]+\.[0-9]+)\.0$') { throw 'Expected x.y.z.0' }
    $actual = 'v' + $Matches[1]
    if ($Tag -and $Tag -cne $actual) { throw "Requested $Tag but built $actual" }
    $Tag = $actual
    if ([Reflection.AssemblyName]::GetAssemblyName($binary.FullName).Version.ToString() -ne $version) {
        throw 'Assembly and file versions differ'
    }

    foreach ($language in 'zh','en') {
        foreach ($theme in 'dark','light','system') {
            $flags = @('--ci')
            if ($language -eq 'en') { $flags += '--english' }
            if ($theme -ne 'dark') { $flags += "--$theme" }
            $tests = @('--fit','--layout')
            if ("$language-$theme" -in 'zh-dark','en-light') {
                $tests += @('--check-search','--paging','--library')
            }
            foreach ($test in $tests) { Invoke-ManagerTest ($flags + $test) }
        }
    }

    Invoke-ManagerTest @('--ci', '--spanish', '--layout')
    $files = @(
        'assets/logo.png','assets/WE-Lite.ico','LICENSE','README.md','README.en.md',
        'CHANGELOG.md','SECURITY.md','TROUBLESHOOTING.md','languages/README.md',
        'languages/es.json','bin/WE-Lite.exe','tests/fixtures/workshop.html'
    )
    if (Test-Path docs -PathType Container) {
        $files += @(Get-ChildItem docs -Recurse -File | Where-Object Extension -In '.md','.png','.gif','.webp' |
            ForEach-Object { [IO.Path]::GetRelativePath($stage, $_.FullName).Replace('\','/') } | Sort-Object)
    }
    $name = "WE-Lite-Manager-$Tag-win-x64.zip"
    $path = Join-Path $out $name
    $zip = [IO.Compression.ZipFile]::Open($path, 'Create')
    try {
        foreach ($file in $files) {
            $item = Get-Item -LiteralPath $file
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $item.FullName, $file)
        }
        [void]$zip.CreateEntry('SteamCMD/')
    } finally { $zip.Dispose() }
    $check = Join-Path $scratch 'check'
    [IO.Compression.ZipFile]::ExtractToDirectory($path, $check)
    foreach ($file in $files) {
        $copy = Join-Path $check $file
        if ((Get-FileHash -LiteralPath $copy).Hash -ne (Get-FileHash -LiteralPath $file).Hash) {
            throw "Verification failed for $file"
        }
    }
    $hash = (Get-FileHash $path).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText((Join-Path $out 'SHA256SUMS.txt'), "$hash  $name`n", [Text.Encoding]::ASCII)
    Write-Host "$Tag verified at $out"
    if ($env:GITHUB_ACTIONS -eq 'true' -and $env:GITHUB_OUTPUT) {
        "tag=$Tag","hash=$hash","directory=$out" | Add-Content $env:GITHUB_OUTPUT -Encoding utf8
    }
} finally { Pop-Location }
