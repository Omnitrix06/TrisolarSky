param([string]$Sdk=$env:ANDROID_HOME,[string]$Jdk=$env:JAVA_HOME,[switch]$AssetsOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$local=Join-Path $env:LOCALAPPDATA 'TrisolarBuild'
if(!$Sdk){$Sdk="$local\sdk"}
if(!$Jdk){$Jdk="$local\jdk"}
$bt="$Sdk\build-tools\37.0.0"
$jar="$Sdk\platforms\android-37.0\android.jar"
if(!(Test-Path -LiteralPath $jar)){$jar="$Sdk\platforms\android-37\android.jar"}
$w="$local\output19"
$jdkBin="$Jdk\bin"
New-Item -ItemType Directory -Path "$w\gen","$w\res\drawable-nodpi","$w\assets","$w\dex","$w\checks","$local\release","$root\dist" -Force|Out-Null
function Invoke-BuildStep([string]$exe) {
    & $exe @args
    if ($LASTEXITCODE -ne 0){throw "Build step failed ($LASTEXITCODE) $exe"}
}
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Invoke-BuildStep $csc /nologo /unsafe /codepage:65001 /optimize+ /main:Assets "/out:$w\assets.exe" "/resource:assets\nebula.png,nebula.png" "/resource:assets\spiral.png,spiral.png" src\*.cs android\Assets.cs
Invoke-BuildStep "$w\assets.exe" $w "$root\dist\经典银河预览.png"
if ($AssetsOnly){return}
foreach($p in @('values','xml','drawable')){
    Copy-Item -LiteralPath "android\res\$p" -Destination "$w\res" -Force -Recurse
}
Copy-Item -LiteralPath android\AndroidManifest.xml -Destination "$w\AndroidManifest.xml" -Force
Invoke-BuildStep "$bt\aapt2.exe" compile --dir "$w\res" -o "$w\compiled.zip"
Invoke-BuildStep "$bt\aapt2.exe" link -o "$w\base.apk" -I $jar --manifest "$w\AndroidManifest.xml" -A "$w\assets" --java "$w\gen" "$w\compiled.zip"
$sources=@((Get-ChildItem -LiteralPath 'android\src',"$w\gen" -Filter '*.java' -Recurse).FullName)
$classes=Join-Path $w ('classes-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $classes | Out-Null
try {
    Invoke-BuildStep "$jdkBin\javac.exe" "-J-XX:ActiveProcessorCount=4" -encoding UTF-8 --release 8 -classpath $jar "-g:none" -d $classes @sources
    Invoke-BuildStep "$jdkBin\jar.exe" cf "$w\classes.jar" -C $classes .
} finally {
    $dir=Get-Item -LiteralPath $classes
    if($dir.Parent.FullName -eq (Get-Item -LiteralPath $w).FullName -and $dir.Name -match '^classes-[0-9a-f]{32}$' -and !($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)){
        Remove-Item -LiteralPath $dir.FullName -Recurse
    }
}
Invoke-BuildStep "$jdkBin\java.exe" "-XX:ActiveProcessorCount=4" -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --release --min-api 31 --lib $jar --output "$w\dex" "$w\classes.jar"
Invoke-BuildStep "$jdkBin\jar.exe" uf "$w\base.apk" -C "$w\dex" classes.dex
Invoke-BuildStep "$bt\zipalign.exe" -f 4 "$w\base.apk" "$w\aligned.apk"
$key="$local\release\sky.p12"
$pass="$local\release\sky.dpapi"
try {
    if(!(Test-Path -LiteralPath $pass)){
        if(Test-Path -LiteralPath $key){throw 'Missing signing credential'}
        $random=New-Object byte[] 32
        [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($random)
        ConvertTo-SecureString ([Convert]::ToBase64String($random)) -AsPlainText -Force | ConvertFrom-SecureString | Set-Content -LiteralPath $pass -Encoding ASCII
    }
    $secure=ConvertTo-SecureString (Get-Content -LiteralPath $pass)
    $env:TRISOLAR_KEY=([Net.NetworkCredential]::new('',$secure)).Password
    if(!(Test-Path -LiteralPath $key)){
        Invoke-BuildStep "$jdkBin\keytool.exe" -genkeypair -keystore $key -storetype PKCS12 -alias sky "-storepass:env" TRISOLAR_KEY -keyalg RSA -keysize 3072 -validity 12000 -dname 'CN=Trisolar Sky'
    }
    Invoke-BuildStep "$jdkBin\java.exe" -jar "$bt\lib\apksigner.jar" sign --ks $key --ks-pass env:TRISOLAR_KEY --v4-signing-enabled false --out "$w\sky.apk" "$w\aligned.apk"
}finally{Remove-Item Env:TRISOLAR_KEY -ErrorAction SilentlyContinue}
Invoke-BuildStep "$jdkBin\java.exe" -jar "$bt\lib\apksigner.jar" verify --verbose "$w\sky.apk"
Invoke-BuildStep "$bt\zipalign.exe" -c 4 "$w\sky.apk"
Copy-Item -LiteralPath "$w\sky.apk" -Destination "dist\三体星轨-安卓.apk" -Force
Get-Item -LiteralPath 'dist\三体星轨-安卓.apk'|Select-Object FullName,Length
