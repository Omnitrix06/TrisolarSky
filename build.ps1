$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path work,dist -Force | Out-Null
& $compiler /nologo /codepage:65001 /out:work\icon.exe build\Icon.cs
if ($LASTEXITCODE) { throw "Icon compilation failed" }
& .\work\icon.exe work\sky.ico
if ($LASTEXITCODE) { throw "Icon generation failed" }
$exe = 'dist\三体星轨.exe'
& $compiler /nologo /target:winexe /platform:x64 /unsafe /codepage:65001 /optimize+ /win32icon:work\sky.ico /win32manifest:build\app.manifest /resource:assets\nebula.png,nebula.png /resource:assets\spiral.png,spiral.png "/out:$exe" src\*.cs
if ($LASTEXITCODE) { throw "Wallpaper compilation failed" }
$meter = 'dist\测量桌面占用.exe'
& $compiler /nologo /platform:x64 /optimize+ /codepage:65001 "/out:$meter" tests\DesktopMeter.cs
if ($LASTEXITCODE) { throw "Desktop meter compilation failed" }
Get-Item -LiteralPath $exe,$meter | Select-Object FullName,Length,LastWriteTime
