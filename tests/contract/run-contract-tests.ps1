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
    [string]$BaseUrl = 'http://127.0.0.1:5022'
)

$ErrorActionPreference = 'Stop'
$login = Invoke-RestMethod "$BaseUrl/api/v1/auth/development/login" `
    -Method Post `
    -ContentType 'application/json' `
    -Body '{"subject":"dev-platform-admin","clientId":"anex-web","deviceId":"contract-tests"}'
if ([string]::IsNullOrWhiteSpace($login.access_token)) {
    throw 'The Development login did not return an access token.'
}

$schemathesis = Get-Command schemathesis -ErrorAction Stop
& $schemathesis.Source run "$BaseUrl/openapi/v1.json" `
    --url $BaseUrl `
    --header "Authorization: Bearer $($login.access_token)" `
    --include-method GET `
    --phases examples,coverage `
    --checks not_a_server_error,status_code_conformance,content_type_conformance,response_schema_conformance `
    --max-failures 10 `
    --max-redirects 0 `
    --max-time 180 `
    --request-timeout 30 `
    --workers 2
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}
