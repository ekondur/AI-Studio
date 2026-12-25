param([Parameter(Mandatory)][string]$Tag)

$ErrorActionPreference = 'Stop'
if ($Tag -cnotmatch '^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
    throw 'Expected a stable release tag such as v3.5.0.'
}
$version = $Tag.Substring(1)
foreach ($part in $version.Split('.')) {
    if ([int]$part -gt 65534) { throw 'Assembly version components cannot exceed 65534.' }
}

# VSIX Synchronizer is a Visual Studio design-time tool. Update both inputs on the runner.
$manifestPath = (Resolve-Path 'source.extension.vsixmanifest').Path
[xml]$manifest = Get-Content -Raw -LiteralPath $manifestPath
$metadata = $manifest.PackageManifest.Metadata
if ($metadata.Description.InnerText.Length -gt 280) {
    throw 'VsixPublisher allows up to 280 characters in the description.'
}
$metadata.Identity.Version = $version
$metadata.ReleaseNotes = "https://github.com/ekondur/AI-Studio/releases/tag/$Tag"
$manifest.Save($manifestPath)

$source = Get-Content -Raw source.extension.cs
$pattern = 'public const string Version = "[^"]+";'
if ([regex]::Matches($source, $pattern).Count -ne 1) { throw 'Expected one Vsix.Version constant.' }
$source -replace $pattern, ('public const string Version = "{0}";' -f $version) |
    Set-Content -NoNewline -Encoding utf8 source.extension.cs

msbuild 'AI Studio.csproj' -restore -t:Rebuild -p:Configuration=Release -p:DeployExtension=false -p:CreateVsixContainer=true
if ($LASTEXITCODE -ne 0) { throw 'VSIX build failed.' }

$files = @(Get-ChildItem bin/Release -File -Filter '*.vsix')
if ($files.Count -ne 1) { throw 'Expected exactly one Release VSIX.' }
$archive = [System.IO.Compression.ZipFile]::OpenRead($files[0].FullName)
try {
    $packaged = [xml]::new()
    $packaged.Load($archive.GetEntry('extension.vsixmanifest').Open())
    $identity = $packaged.PackageManifest.Metadata.Identity
    if ($identity.Id -cne 'AI_Studio.74F4FED3-20F1-4F08-BEC5-1219C8EDC2AD' -or $identity.Version -cne $version) {
        throw "Unexpected VSIX identity or version for $Tag."
    }
    # VsixPublisher splits on semicolons, then enforces 50 characters per tag.
    foreach ($keyword in $packaged.PackageManifest.Metadata.Tags.Split(';')) {
        if ($keyword.Length -gt 50 -or $keyword.Contains(',')) {
            throw 'Use semicolon-separated VSIX tags of at most 50 characters each.'
        }
    }
    Write-Host "Verified $($identity.Id) $version"
} finally {
    $archive.Dispose()
}

# VsixPublisher uses the filename verbatim as a relative package part URI.
if ($files[0].Name -cne 'AI-Studio.vsix') {
    Rename-Item -LiteralPath $files[0].FullName -NewName 'AI-Studio.vsix'
}
