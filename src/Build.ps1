$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
try {
    $env:TEMP=$PWD.Path
    $env:TMP=$PWD.Path
    $csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $sources=@('/nologo','/optimize+','/platform:x64','/r:System.Web.Extensions.dll','src\Launcher.cs','src\Settings.cs','src\Network.cs','src\FixedNode.cs')
    & $csc /target:winexe /out:FlClashAutoStart.exe @sources
    if($LASTEXITCODE){throw 'Build failed'}
    & $csc /out:Tests.exe /main:Tests @sources src\Tests.cs
    if($LASTEXITCODE){throw 'Test build failed'}
}finally{
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
    Pop-Location
}
