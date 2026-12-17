$ErrorActionPreference = 'Stop'
$files = @(Get-ChildItem "$env:RUNNER_TEMP/vsix" -File -Filter '*.vsix')
if ($files.Count -ne 1) { throw 'Expected one verified VSIX artifact.' }
$manifest = (Resolve-Path '.github/marketplace.json').Path
$publisher = (Get-Content -Raw -LiteralPath $manifest | ConvertFrom-Json).publisher
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$tool = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VSSDK -find 'VSSDK\VisualStudioIntegration\Tools\Bin\VsixPublisher.exe'
if (!$tool) { throw 'VsixPublisher.exe was not found in the Visual Studio SDK.' }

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

& $tool publish -payload $files[0].FullName -publishManifest $manifest -personalAccessToken $credential
if ($LASTEXITCODE -ne 0) { throw 'Marketplace publication failed.' }
