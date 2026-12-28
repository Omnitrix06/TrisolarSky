$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    New-Item -ItemType Directory -Path work -Force | Out-Null
    foreach ($test in 'LabCheck','EditorCheck','PhysicsCheck','OrbitAccuracy','ClimateCheck','FinaleCheck','SkyCheck','EventCheck','DeskCheck','DragCheck','FreshCheck','ResumeCheck','TrailCheck','ResolutionCheck','LayerCheck','ReadoutCheck','EvolutionCheck','PairCheck','ExitCheck') {
        $main = if ($test -in 'DeskCheck','DragCheck','ExitCheck') { 'Trisolar.Wallpaper' } else { $test }
        $exe = ".\work\$test.exe"
        & $csc /nologo /platform:x64 /unsafe /codepage:65001 /optimize+ /resource:assets\nebula.png,nebula.png /resource:assets\spiral.png,spiral.png "/out:$exe" "/main:$main" src\*.cs "tests\$test.cs"
        if ($LASTEXITCODE) { throw "Failed to build $test" }
        & $exe
        if ($LASTEXITCODE) { throw "Failed $test" }
        "PASS $test"
    }
} finally {
    Pop-Location
}
