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
$tool = (Resolve-Path "$directory/tools/vssdk/bin/VsixPublisher.exe").Path

# WebApi references 5.2.3.0, but BuildTools 17.9 ships 5.2.7.0 without a
# redirect. Patch only the extracted publisher's .NET Framework config.
$bin = Split-Path $tool
$formatting = [Reflection.AssemblyName]::GetAssemblyName("$bin/lib/System.Net.Http.Formatting.dll")
if ($formatting.FullName -ne 'System.Net.Http.Formatting, Version=5.2.7.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35') {
    throw 'Review the VsixPublisher HTTP formatting redirect for the new assembly.'
}
[xml]$config = Get-Content -LiteralPath "$tool.config" -Raw
$redirect = $config.CreateDocumentFragment()
$redirect.InnerXml = @'
<dependentAssembly xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity name="System.Net.Http.Formatting" publicKeyToken="31bf3856ad364e35" culture="neutral" />
  <bindingRedirect oldVersion="5.2.3.0" newVersion="5.2.7.0" />
</dependentAssembly>
'@
$binding = $config.GetElementsByTagName('assemblyBinding', 'urn:schemas-microsoft-com:asm.v1').Item(0)
[void]$binding.AppendChild($redirect)
$config.Save("$tool.config")
$tool
