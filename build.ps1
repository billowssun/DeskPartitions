$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$v = (Get-Content VERSION -Raw).Trim()
if ($v -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
New-Item -ItemType Directory -Force -Path build,dist | Out-Null
[IO.File]::WriteAllBytes("$PSScriptRoot\build\app.ico",[Convert]::FromBase64String((Get-Content src\icon.b64 -Raw)))
foreach ($mode in 'INSTALLED','PORTABLE') {
    $out = if ($mode -eq 'PORTABLE') {'DeskPartitions-Portable.exe'} else {'DeskPartitions.exe'}
    & $csc /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu /define:$mode /win32icon:build\app.ico /out:build\$out /win32manifest:src\app.manifest /r:Microsoft.VisualBasic.dll /r:Microsoft.CSharp.dll /r:System.Runtime.Serialization.dll src\FenceApp.cs
    if ($LASTEXITCODE) { throw 'Compilation failed' }
    if ([Reflection.AssemblyName]::GetAssemblyName("$PSScriptRoot\build\$out").Version.ToString(3) -ne $v) { throw 'Version mismatch' }
}
$compiler = @($env:ISCC, "$PSScriptRoot\build\Compiler\ISCC.exe", "$([Environment]::GetFolderPath('ProgramFilesX86'))\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
if (!$compiler) { throw 'Install Inno Setup 6 or set ISCC to the path of ISCC.exe' }
& $compiler /Qp /DAppVer=$v setup.iss
if ($LASTEXITCODE) { throw 'Installer build failed' }
$setup = "dist\DeskPartitions-v$v-Setup.exe"
$zip = "dist\DeskPartitions-v$v-Portable.zip"
Compress-Archive -Path build\DeskPartitions-Portable.exe,README.md,LICENSE -DestinationPath $zip -Force
Expand-Archive $zip -DestinationPath build\check -Force
if ((Get-FileHash build\check\DeskPartitions-Portable.exe).Hash -ne (Get-FileHash build\DeskPartitions-Portable.exe).Hash) { throw 'Package mismatch' }
Get-FileHash -Algorithm SHA256 -Path $setup,$zip | ForEach-Object {
    $_.Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($_.Path)
} | Set-Content dist\SHA256SUMS.txt -Encoding ascii
Get-Content dist\SHA256SUMS.txt
