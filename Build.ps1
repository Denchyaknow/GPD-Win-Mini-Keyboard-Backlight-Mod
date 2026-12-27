param([string]$Zig='zig')
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $version=& $Zig version
    if($version -ne '0.14.1'){throw 'Use Zig 0.14.1 for the reference build.'}
    & $Zig cc -target x86_64-windows-gnu -std=c11 -Wall -Wextra -Werror -Os -s '-Wl,--subsystem,windows' src/MiniGlow.c -o MiniGlowService.exe -luser32 -ladvapi32
    if($LASTEXITCODE){throw 'Compilation failed'}
    $p=Start-Process .\MiniGlowService.exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
    if($p.ExitCode){throw "Self-test failed: $($p.ExitCode)"}
    $mock=Join-Path $env:TEMP ("MiniGlow-test-"+[Guid]::NewGuid().ToString()+".exe")
    try {
        & $Zig cc -target x86_64-windows-gnu -std=c11 -Wall -Wextra -Werror -O0 -s src/Mock.c -o $mock -luser32 -ladvapi32
        if($LASTEXITCODE){throw 'Mock build failed'}
        & $mock
        if($LASTEXITCODE){throw 'Mock controller test failed'}
    } finally {if(Test-Path -LiteralPath $mock){Remove-Item -LiteralPath $mock}}
    $hash=(Get-FileHash MiniGlowService.exe).Hash
    Write-Host "Self-test passed. SHA-256 $hash"
    if(!(Select-String -Path Menu.ps1 -Pattern $hash -SimpleMatch -Quiet)){
        Write-Warning 'Build differs from the package. Review changes before updating the exeHash in Menu.ps1.'
    }
} finally {Pop-Location}
