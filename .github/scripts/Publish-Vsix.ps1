$ErrorActionPreference = 'Stop'
$payload = Get-Item -LiteralPath "$env:RUNNER_TEMP/vsix/AI-Studio.vsix"
$manifest = (Resolve-Path '.github/marketplace.json').Path
$publisher = (Get-Content -Raw -LiteralPath $manifest | ConvertFrom-Json).publisher
$tool = & "$PSScriptRoot/Get-VsixPublisher.ps1"

# Use the Marketplace exchange implemented in microsoft/vscode-vsce src/oidc.ts.
# The Visual Studio VSIX uploader accepts the short-lived credential in its token argument.
$tokenUrl = "$env:ACTIONS_ID_TOKEN_REQUEST_URL&audience=marketplace.visualstudio.com"
$idToken = (Invoke-RestMethod -Uri $tokenUrl -Headers @{
    Authorization = "Bearer $env:ACTIONS_ID_TOKEN_REQUEST_TOKEN"
} -MaximumRedirection 0).value
if (!$idToken) { throw 'GitHub did not issue an OIDC token.' }
Write-Host "::add-mask::$idToken"

$exchange = Invoke-RestMethod -Method Post -MaximumRedirection 0 -ContentType 'application/json' `
    -Uri 'https://marketplace.visualstudio.com/_apis/gallery/token?api-version=7.2-preview.1' `
    -Headers @{ Authorization = "FederatedToken $idToken" } `
    -Body (@{ publisherName = $publisher } | ConvertTo-Json)
$credential = $exchange.credential
if (!$credential) { throw 'Marketplace did not issue a publishing credential.' }
Write-Host "::add-mask::$credential"

& $tool publish -payload $payload.FullName -publishManifest $manifest -personalAccessToken $credential
if ($LASTEXITCODE -ne 0) {
    Write-Host "::error::VsixPublisher exit code $LASTEXITCODE"
    throw "Marketplace publication failed."
}
