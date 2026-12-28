param([string]$Jdk=$env:JAVA_HOME)
$ErrorActionPreference='Stop'
$android=Split-Path -Parent $PSScriptRoot
$local=Join-Path $env:LOCALAPPDATA 'TrisolarBuild'
if(!$Jdk){$Jdk="$local\jdk"}
$out=Join-Path $local 'output19'
& "$android\build.ps1" -Jdk $Jdk -AssetsOnly
$ui='Control','LayoutEditor','OrbitEditor','SkyPaint','SkyService','World'
$sources=Get-ChildItem -LiteralPath "$android\src" -Filter '*.java' |
    Where-Object {$_.BaseName -notin $ui} | ForEach-Object {$_.FullName}
& "$Jdk\bin\javac.exe" -J-XX:ActiveProcessorCount=4 -encoding UTF-8 --release 8 -d "$out\checks" @sources "$out\gen\Seeds.java" "$PSScriptRoot\CoreCheck.java"
if($LASTEXITCODE){throw 'Android core compilation failed'}
& "$Jdk\bin\java.exe" -XX:ActiveProcessorCount=4 -Xmx12m -cp "$out\checks" app.trisolar.sky.CoreCheck "$out\assets\orbits"
if($LASTEXITCODE){throw 'Android core regression failed'}
