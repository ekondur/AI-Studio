$ErrorActionPreference = 'Stop'

# Keep the publisher, its binding redirects and System.Memory together. The
# installation on windows-2022 has shipped mismatched versions of these files.
$version = '17.9.3174'
$hash = '27fcd91671127356604fd3ad783e3dc8854f29758fa17a23760cb06bcc910d0b'
$zip = Join-Path $env:RUNNER_TEMP 'vsixpublisher.zip'
$directory = Join-Path $env:RUNNER_TEMP 'vsixpublisher'
Invoke-WebRequest -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.vssdk.buildtools/$version/microsoft.vssdk.buildtools.$version.nupkg" -OutFile $zip
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $hash) {
    throw 'Unexpected Microsoft.VSSDK.BuildTools package checksum.'
}
[System.IO.Compression.ZipFile]::ExtractToDirectory($zip, $directory)
(Resolve-Path "$directory/tools/vssdk/bin/VsixPublisher.exe").Path
