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
    [ValidateSet('Sqlite', 'Postgres')]
    [string]$Provider = 'Sqlite',
    [string]$ConnectionString,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
    if ($Provider -eq 'Sqlite') {
        $ConnectionString = 'Data Source=./anex.db'
    }
    else {
        throw 'Pass -ConnectionString with the PostgreSQL connection string. Do not put a real password in a committed file.'
    }
}

$InfrastructureProject = Join-Path $RepoRoot 'src\backend\Anex.Infrastructure\Anex.Infrastructure.csproj'
[xml]$projectXml = Get-Content -LiteralPath $InfrastructureProject -Raw
$designPackage = $projectXml.SelectSingleNode("//*[local-name()='PackageReference' and @Include='Microsoft.EntityFrameworkCore.Design']")
if ($null -eq $designPackage) {
    throw 'Microsoft.EntityFrameworkCore.Design was not found in Anex.Infrastructure.csproj.'
}
$toolVersion = $designPackage.GetAttribute('Version')

$toolDirectory = Join-Path $RepoRoot 'artifacts\tools'
$toolName = if ($IsWindows) { 'dotnet-ef.exe' } else { 'dotnet-ef' }
$toolPath = Join-Path $toolDirectory $toolName
if (-not (Test-Path -LiteralPath $toolPath)) {
    New-Item -ItemType Directory -Path $toolDirectory -Force | Out-Null
    dotnet tool install dotnet-ef --tool-path $toolDirectory --version $toolVersion
    if ($LASTEXITCODE -ne 0) { throw 'Unable to install the matching dotnet-ef tool.' }
}

$env:Database__Provider = $Provider
$env:Database__ConnectionString = $ConnectionString
$env:ASPNETCORE_ENVIRONMENT = 'Production'

Push-Location $RepoRoot
try {
    & $toolPath database update `
        --project $InfrastructureProject `
        --startup-project (Join-Path $RepoRoot 'src\backend\Anex.Gateway\Anex.Gateway.csproj') `
        --context AnexDbContext `
        --configuration $Configuration
    if ($LASTEXITCODE -ne 0) { throw 'Database migration failed.' }
    Write-Host "Applied $Provider migrations."
}
finally {
    Pop-Location
}
