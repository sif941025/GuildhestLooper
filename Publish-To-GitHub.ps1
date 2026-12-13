param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^https://github\.com/[^/]+/[^/]+(?:\.git)?$')]
    [string]$RepositoryUrl
)

$ErrorActionPreference = 'Stop'

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw 'Git was not found. Install Git for Windows or GitHub Desktop, then run this script again.'
}

if (-not (Test-Path '.git')) {
    git init
    if ($LASTEXITCODE -ne 0) { throw 'git init failed.' }
}

git branch -M main
if ($LASTEXITCODE -ne 0) { throw 'Could not set the main branch.' }

git add .
if ($LASTEXITCODE -ne 0) { throw 'git add failed.' }

git diff --cached --quiet
if ($LASTEXITCODE -eq 0) {
    Write-Host 'No new files to commit.'
} else {
    git commit -m 'Initial release: v1.0.2'
    if ($LASTEXITCODE -ne 0) { throw 'git commit failed. Check your Git name/email configuration.' }
}

$remote = git remote get-url origin 2>$null
if ($LASTEXITCODE -eq 0) {
    git remote set-url origin $RepositoryUrl
} else {
    git remote add origin $RepositoryUrl
}
if ($LASTEXITCODE -ne 0) { throw 'Could not configure the origin remote.' }

git push -u origin main
if ($LASTEXITCODE -ne 0) { throw 'Push failed. Complete GitHub sign-in when prompted, then retry.' }

Write-Host ''
Write-Host 'GitHub upload completed successfully.' -ForegroundColor Green
Write-Host "Repository: $RepositoryUrl"
