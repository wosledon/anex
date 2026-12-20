# Copyright 2026 Anex contributors
# Licensed under the Apache License, Version 2.0 (the "License");
# you may not use this file except in compliance with the License.
# You may obtain a copy of the License at
# http://www.apache.org/licenses/LICENSE-2.0
# Unless required by applicable law or agreed to in writing, software
# distributed under the License is distributed on an "AS IS" BASIS,
# WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
# See the License for the specific language governing permissions and
# limitations under the License.

[CmdletBinding()]
param(
    [ValidateSet('win-x64', 'win-arm64', 'osx-x64', 'osx-arm64', 'linux-x64', 'linux-arm64')]
    [string]$Rid = 'linux-x64',
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$OutputDirectory,
    [switch]$SkipFrontendBuild
)

$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $RepoRoot "artifacts\publish\backend\$Rid"
}
elseif (-not [IO.Path]::IsPathRooted($OutputDirectory)) {
    $OutputDirectory = Join-Path $RepoRoot $OutputDirectory
}
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)

Push-Location $RepoRoot
try {
    if (-not $SkipFrontendBuild) {
        Push-Location (Join-Path $RepoRoot 'src\frontend')
        try {
            $env:VITE_API_MODE = 'live'
            npm ci
            if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }
            npm run build
            if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
        }
        finally {
            Pop-Location
        }
    }

    $FrontendDist = Join-Path $RepoRoot 'src\frontend\dist'
    if (-not (Test-Path (Join-Path $FrontendDist 'index.html'))) {
        throw "Frontend assets are missing. Run npm ci and npm run build in src/frontend first."
    }

    if (Test-Path $OutputDirectory) {
        Remove-Item $OutputDirectory -Recurse -Force
    }
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

    dotnet publish (Join-Path $RepoRoot 'src\backend\Anex.Gateway\Anex.Gateway.csproj') `
        --configuration $Configuration `
        --runtime $Rid `
        --self-contained true `
        --output $OutputDirectory `
        -p:UseAppHost=true `
        -p:DebugType=None `
        -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw 'Backend publish failed.' }

    Get-ChildItem -LiteralPath $OutputDirectory -File |
        Where-Object { $_.Name -in @('appsettings.Development.json', 'appsettings.Local.json') } |
        Remove-Item -Force

    $WebRoot = Join-Path $OutputDirectory 'wwwroot'
    New-Item -ItemType Directory -Path $WebRoot -Force | Out-Null
    Copy-Item -Path (Join-Path $FrontendDist '*') -Destination $WebRoot -Recurse -Force

    $manifest = Get-ChildItem -Path $OutputDirectory -File -Recurse |
        Where-Object { $_.Name -ne 'SHA256SUMS' } |
        Sort-Object FullName |
        ForEach-Object {
            $relativePath = [IO.Path]::GetRelativePath($OutputDirectory, $_.FullName).Replace('\', '/')
            $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash.ToLowerInvariant()
            "$hash  $relativePath"
        }
    [IO.File]::WriteAllLines((Join-Path $OutputDirectory 'SHA256SUMS'), $manifest, [Text.UTF8Encoding]::new($false))

    Write-Host "Published backend for $Rid to $OutputDirectory"
}
finally {
    Pop-Location
}
