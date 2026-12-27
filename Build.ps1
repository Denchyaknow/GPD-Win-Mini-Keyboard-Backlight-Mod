param([string]$Zig='zig')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    if((& $Zig version) -ne '0.14.1'){throw 'Use Zig 0.14.1.'}
    $null=New-Item -ItemType Directory -Force -Path dist,build
    $flags=@('cc','-target','x86_64-windows-gnu','-std=c11','-Wall','-Wextra','-Werror','-s')
    & $Zig @flags -O0 src/Mock.c -o build/test.exe -luser32 -ladvapi32
    if($LASTEXITCODE){throw 'Test compilation failed'}
    & .\build\test.exe
    if($LASTEXITCODE){throw 'Controller tests failed'}
    & $Zig @flags -Os '-Wl,--subsystem,windows' src/MiniGlow.c -o build/MiniGlowService.exe -luser32 -ladvapi32
    if($LASTEXITCODE){throw 'Service compilation failed'}
    $bytes=[IO.File]::ReadAllBytes("$PWD\build\MiniGlowService.exe")
    if([BitConverter]::ToUInt16($bytes,[BitConverter]::ToInt32($bytes,60)+92) -ne 2){throw 'Service must be windowless'}
    if([Text.Encoding]::ASCII.GetString($bytes) -match 'GetAsyncKeyState|GetKeyboardState|SetWindowsHookEx|RegisterHotKey|GetRawInputData'){throw 'Unexpected keyboard API'}
    $base='MiniGlow-WinMini2025-v1.1.0-x64'
    $exe="dist\$base.exe"
    $zip="dist\$base.zip"
    & "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /warnaserror+ /r:System.ServiceProcess.dll /win32manifest:src\Setup.manifest /resource:build\MiniGlowService.exe,MiniGlowService.exe "/out:$exe" src\Setup.cs
    if($LASTEXITCODE){throw 'Setup compilation failed'}
    $preview=& ".\$exe" --preview
    $hash=(Get-FileHash build\MiniGlowService.exe).Hash
    if($LASTEXITCODE -or $preview -notcontains "Service SHA-256: $hash"){throw 'Embedded service differs'}
    foreach($item in '1   Install MiniGlow','2   Exit','2   Turn MiniGlow on','2   Turn MiniGlow off'){
        if(($preview -match $item).Count -ne 1){throw "Missing menu choice: $item"}
    }
    if(($preview -match '3   Exit').Count -ne 2){throw 'Installed menu check failed'}
    if(($preview | Where-Object {$_.StartsWith('  |') -and $_.Length -ne 68})){throw 'Panel alignment failed'}
    Compress-Archive -LiteralPath $exe,README.md,Example.png -DestinationPath $zip -Force
    $sums=foreach($asset in $exe,$zip){
        '{0}  {1}' -f (Get-FileHash $asset).Hash.ToLowerInvariant(),(Split-Path -Leaf $asset)
    }
    $sums | Set-Content dist\SHA256SUMS.txt -Encoding ASCII
    $sums
}finally{Pop-Location}
