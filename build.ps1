# Builds SensAngle.exe, runs its self-test, and makes the release package:
#   dist\SensAngle-<version>-windows.zip   (exe + unmodified RawAccel release files + OKU-BENI.txt)
# Uses the C# compiler that ships with Windows (.NET Framework 4).
param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$rawaccel = 'vendor\RawAccel_v1.7.1'

& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /codepage:65001 /target:winexe /out:SensAngle.exe `
    /reference:System.ServiceProcess.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll SensAngle.cs
if ($LASTEXITCODE -ne 0) { throw "Derleme başarısız" }

$test = Start-Process .\SensAngle.exe -ArgumentList '--selftest' -Wait -PassThru
if ($test.ExitCode -ne 0) { throw "Self-test başarısız" }

# Staged in a fresh temp folder, so a dist\SensAngle you run the program from (with your settings.json) is never touched.
$stage = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
$pkg = "$stage\SensAngle"
New-Item -ItemType Directory $pkg | Out-Null
Copy-Item "$rawaccel\*" $pkg -Recurse
Copy-Item SensAngle.exe, OKU-BENI.txt, NOTICE $pkg
Copy-Item LICENSE "$pkg\LICENSE-SensAngle.txt"   # LICENSE in the package is Raw Accel's
$zip = "dist\SensAngle-$Version-windows.zip"
New-Item -ItemType Directory dist -Force | Out-Null
Compress-Archive -Path $pkg -DestinationPath $zip -Force
Remove-Item $stage -Recurse -Force

Write-Host "Derlendi ve test edildi: $PSScriptRoot\SensAngle.exe"
Write-Host "Paket: $PSScriptRoot\$zip"
