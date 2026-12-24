$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
New-Item -ItemType Directory -Force -Path build,dist | Out-Null
[IO.File]::WriteAllBytes("$PSScriptRoot\build\app.ico",[Convert]::FromBase64String((Get-Content src\icon.b64 -Raw)))
& $csc /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu /win32icon:build\app.ico /out:dist\DeskPartitions.exe /win32manifest:src\app.manifest /r:Microsoft.VisualBasic.dll /r:Microsoft.CSharp.dll /r:System.Runtime.Serialization.dll src\FenceApp.cs
if ($LASTEXITCODE) { throw 'Compilation failed' }
$v = [Reflection.AssemblyName]::GetAssemblyName("$PSScriptRoot\dist\DeskPartitions.exe").Version.ToString(3)
$zip = "dist\DeskPartitions-v$v-Windows.zip"
Compress-Archive -Path dist\DeskPartitions.exe,README.md,LICENSE -DestinationPath $zip -Force
Get-FileHash -Algorithm SHA256 -Path dist\DeskPartitions.exe,$zip | ForEach-Object {
    $_.Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_.Path)
} | Set-Content dist\SHA256SUMS.txt -Encoding ascii
Get-Content dist\SHA256SUMS.txt
