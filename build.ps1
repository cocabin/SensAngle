# Builds SensAngle.exe, runs its self-test, and makes the shareable package:
#   dist\SensAngle\      exe + unmodified RawAccel release files + OKU-BENI.txt
#   dist\SensAngle.zip
# Uses the C# compiler that ships with Windows (.NET Framework 4).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$rawaccel = 'vendor\RawAccel_v1.7.1'

& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /codepage:65001 /target:winexe /out:SensAngle.exe `
    /reference:System.ServiceProcess.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll SensAngle.cs
if ($LASTEXITCODE -ne 0) { throw "Derleme başarısız" }

$test = Start-Process .\SensAngle.exe -ArgumentList '--selftest' -Wait -PassThru
if ($test.ExitCode -ne 0) { throw "Self-test başarısız" }

$pkg = 'dist\SensAngle'
# dist is rebuilt from scratch; refuse if someone has been running the program from it (their RawAccel settings live there).
if (Test-Path "$pkg\settings.json") { throw "$pkg içinde settings.json var: program buradan kullanılmış. Ayarı kaybetmemek için o klasörü başka yere taşı, sonra tekrar derle." }
if (Test-Path dist) { Remove-Item dist -Recurse -Force }
New-Item -ItemType Directory $pkg | Out-Null
Copy-Item "$rawaccel\*" $pkg -Recurse
Copy-Item SensAngle.exe, OKU-BENI.txt, NOTICE $pkg
Copy-Item LICENSE "$pkg\LICENSE-SensAngle.txt"   # LICENSE in the package is Raw Accel's
Compress-Archive -Path $pkg -DestinationPath dist\SensAngle.zip

Write-Host "Derlendi ve test edildi: $PSScriptRoot\SensAngle.exe"
Write-Host "Paket: $PSScriptRoot\dist\SensAngle.zip"
