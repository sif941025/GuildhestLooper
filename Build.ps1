$ErrorActionPreference = 'Continue'
$root = $PSScriptRoot
$project = Join-Path $root 'GuildhestLooper.csproj'
$log = Join-Path $root 'Build.log'
$outputDir = Join-Path $root 'Build_Output'
$expectedDll = Join-Path $root 'bin\Release\GuildhestLooper.dll'
$exitCode = 0

if (Test-Path -LiteralPath $log) {
    Remove-Item -LiteralPath $log -Force -ErrorAction SilentlyContinue
}

function Write-Entry {
    param([string]$Text)
    Write-Host $Text
    [System.IO.File]::AppendAllText($script:log, $Text + [Environment]::NewLine, [System.Text.Encoding]::UTF8)
}

function Invoke-DotNet {
    param([string[]]$Arguments)
    $display = 'dotnet ' + (($Arguments | ForEach-Object {
        if ($_ -match '\s') { '"' + $_ + '"' } else { $_ }
    }) -join ' ')
    Write-Entry('> ' + $display)
    $result = & $script:dotnetPath @Arguments 2>&1
    $nativeExit = $LASTEXITCODE
    foreach ($line in $result) {
        Write-Entry([string]$line)
    }
    if ($nativeExit -ne 0) {
        throw "The dotnet command failed with exit code $nativeExit."
    }
}

try {
    Set-Location -LiteralPath $root
    Write-Entry('==================================================')
    Write-Entry('Guildhest Looper v1.0.2 - Dalamud API 15 Build')
    Write-Entry('==================================================')
    Write-Entry('Working directory: ' + $root)
    Write-Entry('Project: ' + $project)
    Write-Entry('')

    if (-not (Test-Path -LiteralPath $project -PathType Leaf)) {
        throw 'GuildhestLooper.csproj was not found beside Build.bat.'
    }

    $dotnetCommand = Get-Command 'dotnet.exe' -ErrorAction SilentlyContinue
    if ($null -eq $dotnetCommand) {
        $dotnetCommand = Get-Command 'dotnet' -ErrorAction SilentlyContinue
    }
    if ($null -eq $dotnetCommand) {
        throw '.NET SDK was not found. Install a .NET 10 SDK or check PATH.'
    }
    $script:dotnetPath = $dotnetCommand.Source
    if ([string]::IsNullOrWhiteSpace($script:dotnetPath)) {
        $script:dotnetPath = $dotnetCommand.Definition
    }

    Write-Entry('[1/3] Checking installed .NET SDKs...')
    Invoke-DotNet -Arguments @('--list-sdks')

    Write-Entry('')
    Write-Entry('[2/3] Restoring NuGet and Dalamud packages...')
    Invoke-DotNet -Arguments @('restore', $project, '--force', '--verbosity', 'minimal')

    $assetsFile = Join-Path $root 'obj\project.assets.json'
    if (-not (Test-Path -LiteralPath $assetsFile -PathType Leaf)) {
        throw 'Restore finished but obj\project.assets.json was not created.'
    }

    Write-Entry('')
    Write-Entry('[3/3] Building Release DLL...')
    Invoke-DotNet -Arguments @('build', $project, '--configuration', 'Release', '--no-restore', '--verbosity', 'minimal')

    if (-not (Test-Path -LiteralPath $expectedDll -PathType Leaf)) {
        $found = Get-ChildItem -LiteralPath (Join-Path $root 'bin\Release') -Filter 'GuildhestLooper.dll' -File -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -ne $found) {
            $expectedDll = $found.FullName
        }
        else {
            throw 'Build reported success, but GuildhestLooper.dll could not be found under bin\Release.'
        }
    }

    if (-not (Test-Path -LiteralPath $outputDir)) {
        New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
    }
    Copy-Item -LiteralPath $expectedDll -Destination (Join-Path $outputDir 'GuildhestLooper.dll') -Force
    Copy-Item -LiteralPath (Join-Path $root 'GuildhestLooper.json') -Destination (Join-Path $outputDir 'GuildhestLooper.json') -Force

    Write-Entry('')
    Write-Entry('BUILD SUCCESSFUL')
    Write-Entry('DLL: ' + $expectedDll)
    Write-Entry('Copy: ' + (Join-Path $outputDir 'GuildhestLooper.dll'))
}
catch {
    $exitCode = 1
    Write-Entry('')
    Write-Entry('BUILD FAILED')
    Write-Entry($_.Exception.Message)
    Write-Entry('Details: ' + ($_ | Out-String).Trim())
}

Write-Entry('')
Write-Entry('Full log: ' + $log)
Write-Entry('Build exit code: ' + $exitCode)
exit $exitCode
