param([ValidateSet('Menu','Check','Install','Uninstall','Start','Stop')][string]$Action='Menu')
$ErrorActionPreference='Stop'
$name='MiniGlow2025'
$homeDir='C:\Program Files\MiniGlow2025'
$exe=Join-Path $homeDir 'MiniGlowService.exe'
$source=Join-Path $PSScriptRoot 'MiniGlowService.exe'
$runKey='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'
$prefs='HKLM:\SOFTWARE\MiniGlow2025'
$modHash='B3896A1CAB0D808FCA31FE2EBCAE045D59DAC690DA87B17C858BB8DA357EB45E'
$modUrl='https://raw.githubusercontent.com/LibreHardwareMonitor/LibreHardwareMonitor/c1b6a530f7f29ed8a9028639184ef9ddc02e038f/LibreHardwareMonitorLib/Resources/PawnIo/LpcIO.bin'
$setupUrl='https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe'
$setupHash='1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032'
$exeHash='77E935DA70FF3EB74D561DD8A244EC955FC7BFEE0BB1E3DF8603EA1813E043DB'
function Assert-Hash($file,$expected){
    if((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected){throw "Unexpected SHA-256 for $file. Get a fresh copy."}
}
function Invoke-Client($file,$option){
    $p=Start-Process -FilePath $file -ArgumentList $option -WindowStyle Hidden -PassThru -Wait
    if($p.ExitCode -ne 0){throw "$option failed ($($p.ExitCode)). Check compatibility and service status."}
}
function Get-State($id){
    $s=[System.ServiceProcess.ServiceController]::new($id)
    try {return $s.Status.ToString()} catch {return 'Not installed'} finally {$s.Dispose()}
}
function Test-PrototypeActive {
    # The old bootstrap can stay open after setup without owning the EC.
    # A running service already owns the exclusive instance mutex itself.
    if((Get-State $name) -eq 'Running'){return $false}
    if(!(Get-Process MiniGlow -ErrorAction SilentlyContinue)){return $false}
    try {
        $mutex=[Threading.Mutex]::OpenExisting('Global\MiniGlowG161702')
        try {
            try {$acquired=$mutex.WaitOne(0)} catch [Threading.AbandonedMutexException] {$acquired=$true}
            if($acquired){$mutex.ReleaseMutex()}
            return !$acquired
        } finally {$mutex.Dispose()}
    } catch [Threading.WaitHandleCannotBeOpenedException] {return $false}
      catch [UnauthorizedAccessException] {return $true}
}
function Test-Elevated {
    $identity=[Security.Principal.WindowsIdentity]::GetCurrent()
    try {
        $principal=[Security.Principal.WindowsPrincipal]::new($identity)
        return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    } finally {$identity.Dispose()}
}
function Show-StatusLine($label,$value){
    $color=switch($value){
        'Running' {'Green'}
        'On' {'Green'}
        'Stopped' {'Yellow'}
        'Not installed' {'Yellow'}
        default {'Gray'}
    }
    Write-Host ('    {0,-18} : ' -f $label) -NoNewline
    Write-Host $value -ForegroundColor $color
}
function Show-State {
    $service=Get-State $name
    $mode=if($service -eq 'Not installed'){'Not configured'}
        elseif((Get-ItemProperty $prefs -Name AlwaysOn -ErrorAction SilentlyContinue).AlwaysOn -eq 0){'Off (stock timeout)'}
        elseif($service -eq 'Running'){'On'}else{'On (paused)'}
    $helper=if(Get-Process MiniGlowService -ErrorAction SilentlyContinue | Where-Object SessionId -eq (Get-Process -Id $PID).SessionId){'Running'}else{'Inactive'}
    Write-Host '  +==========================================================+' -ForegroundColor Cyan
    Write-Host '  |           GPD WIN MINI KEYBOARD BACKLIGHT MOD            |' -ForegroundColor White
    Write-Host '  +==========================================================+' -ForegroundColor Cyan
    Write-Host '    Hello, night owl!                        MiniGlow 0.1.1' -ForegroundColor Gray
    Write-Host ''
    Write-Host '  -- STATUS --------------------------------------------------' -ForegroundColor Cyan
    Show-StatusLine 'PawnIO driver' (Get-State 'PawnIO')
    Show-StatusLine 'MiniGlow service' $service
    Show-StatusLine 'Always-on' $mode
    Show-StatusLine 'Hotkey helper' $helper
    if(Test-PrototypeActive){Write-Host '    Note: Close the old MiniGlow console before installing.' -ForegroundColor Yellow}
}
function Show-Choices {
    Write-Host ''
    Write-Host '  -- MENU ----------------------------------------------------' -ForegroundColor Cyan
    Write-Host '    [1] Install / update          [2] Toggle always-on'
    Write-Host '    [3] Start service             [4] Stop until restart'
    Write-Host '    [5] Uninstall                 [R] Refresh status'
    Write-Host '    [Q] Quit menu'
    Write-Host ''
    Write-Host '  +-- OPTIONAL SHORTCUT  /  AFTER INSTALLATION --------------+' -ForegroundColor DarkCyan
    Write-Host '  |  Toggle       : Ctrl + F12  (hold for 5 seconds)         |' -ForegroundColor Gray
    Write-Host '  |  One pulse    : Stock timeout                            |' -ForegroundColor Gray
    Write-Host '  |  Two pulses   : Always-on                                |' -ForegroundColor Gray
    Write-Host '  +----------------------------------------------------------+' -ForegroundColor DarkCyan
    Write-Host ''
}
function Assert-Package {
    if(![Environment]::Is64BitProcess){throw 'Requires x64 Windows PowerShell.'}
    Assert-Hash $source $exeHash
    Invoke-Client $source '--test'
    Invoke-Client $source '--model'
}
function Get-Verified($url,$dest,$hash){
    $ProgressPreference='SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $dest -TimeoutSec 120
    Assert-Hash $dest $hash
}
function Assert-ServicePath {
    $key="HKLM:\SYSTEM\CurrentControlSet\Services\$name"
    if((Test-Path $key) -and (Get-ItemProperty $key).ImagePath -ne ('"'+$exe+'"')){throw 'Service name is already in use by another program.'}
    if((Test-Path $homeDir) -and ((Get-Item $homeDir).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Unexpected install folder link.'}
}
function Stop-Glow {
    if((Get-State $name) -notin 'Not installed','Stopped'){Stop-Service -Name $name}
    Get-Process -Name MiniGlowService -ErrorAction SilentlyContinue | Where-Object {$_.SessionId -ne 0 -and $_.Path -eq $exe} | Stop-Process -Force
}
function Start-Glow {
    if((Get-State $name) -ne 'Running'){Start-Service -Name $name}
    Start-Sleep -Milliseconds 900
    if((Get-State $name) -ne 'Running'){throw 'Service stopped. Check Services and close competing EC tools.'}
}
function Install-Glow {
    Assert-Package
    if(Test-PrototypeActive){throw 'Close the old MiniGlow console and try again.'}
    if(!(Test-Path $homeDir)){New-Item -ItemType Directory -Path $homeDir | Out-Null}
    if(!(Test-Path 'C:\Program Files\PawnIO\PawnIOLib.dll')){
        $setup=Join-Path $homeDir 'PawnIO_setup.exe'
        Write-Host 'Installing the shared PawnIO driver. Complete its setup wizard.'
        Get-Verified $setupUrl $setup $setupHash
        $p=Start-Process -FilePath $setup -WindowStyle Normal -Wait -PassThru
        if($p.ExitCode -eq 3010){throw 'Restart Windows, then choose Install again.'}
        if($p.ExitCode -ne 0 -or !(Test-Path 'C:\Program Files\PawnIO\PawnIOLib.dll')){throw 'PawnIO setup did not complete.'}
        Remove-Item -LiteralPath $setup
    }
    $mod=Join-Path $homeDir 'LpcIO.bin'
    if(!(Test-Path $mod) -or (Get-FileHash $mod).Hash -ne $modHash){
        Get-Verified $modUrl $mod $modHash
    }
    Stop-Glow
    Copy-Item -LiteralPath $source -Destination $exe -Force
    Assert-Hash $exe $exeHash
    if((Get-State $name) -eq 'Not installed'){
        New-Service -Name $name -DisplayName 'MiniGlow - GPD Win Mini Keyboard Backlight' -BinaryPathName ('"'+$exe+'"') -StartupType Automatic -DependsOn PawnIO -Description 'Refresh the keyboard timer while the display is awake and the lid is open.' | Out-Null
    }else{Set-Service -Name $name -StartupType Automatic}
    if(!(Test-Path $prefs)){New-Item $prefs | Out-Null}
    if($null -eq (Get-ItemProperty $prefs -Name AlwaysOn -ErrorAction SilentlyContinue).AlwaysOn){
        New-ItemProperty -Path $prefs -Name AlwaysOn -PropertyType DWord -Value 1 | Out-Null
    }
    Start-Glow
    New-ItemProperty -Path $runKey -Name $name -PropertyType String -Value ('"'+$exe+'" --keys') -Force | Out-Null
}
function Remove-Glow {
    Stop-Glow
    Remove-ItemProperty $runKey -Name $name -ErrorAction SilentlyContinue
    if((Get-State $name) -ne 'Not installed'){
        & "$env:SystemRoot\System32\sc.exe" delete $name
        if($LASTEXITCODE){throw 'Service removal failed.'}
    }
    Remove-ItemProperty $prefs -Name AlwaysOn -ErrorAction SilentlyContinue
    if((Test-Path $prefs) -and !(Get-Item $prefs).ValueCount -and !(Get-Item $prefs).SubKeyCount){Remove-Item -LiteralPath $prefs}
    foreach($file in 'MiniGlowService.exe','LpcIO.bin','PawnIO_setup.exe'){
        $path=Join-Path $homeDir $file
        if(Test-Path -LiteralPath $path){Remove-Item -LiteralPath $path}
    }
    if((Test-Path $homeDir) -and !(Get-ChildItem -LiteralPath $homeDir -Force)){Remove-Item -LiteralPath $homeDir}
}
function Invoke-AdminAction($verb){
    $arguments='-NoProfile -ExecutionPolicy RemoteSigned -File "'+$PSCommandPath+'" -Action '+$verb
    $p=Start-Process -FilePath "$PSHOME\powershell.exe" -Verb RunAs -ArgumentList $arguments -WindowStyle Normal -Wait -PassThru
    if($p.ExitCode -ne 0){throw "$verb did not finish."}
    if($verb -in 'Install','Start'){Start-Process -FilePath $exe -ArgumentList '--keys' -WindowStyle Hidden}
}
if($Action -eq 'Check'){Show-State; Assert-Package; Write-Host 'Package and model checks passed.'; return}
if($Action -ne 'Menu'){
    try {
        if(!(Test-Elevated)){throw 'Windows did not grant admin rights. Reopen START HERE.bat as administrator and retry.'}
        Assert-ServicePath
        switch($Action){
            Install {Install-Glow}
            Uninstall {Remove-Glow}
            Start {Start-Glow}
            Stop {Stop-Glow}
        }
        exit 0
    }catch{Write-Host ("{0} failed at line {1}: {2}" -f $Action,$_.InvocationInfo.ScriptLineNumber,$_.Exception.Message) -ForegroundColor Red;Read-Host 'Press Enter';exit 1}
}
while($true){
    Clear-Host
    Show-State
    Show-Choices
    try{
        switch((Read-Host '  Choose a menu option').Trim()){
            '1' {
                Assert-Package
                Write-Host 'Close other EC tools. Install a boot service, logon helper, and PawnIO if missing?'
                if((Read-Host '  Y to install') -eq 'Y'){Invoke-AdminAction Install}
            }
            '2' {Invoke-Client $exe '--toggle'; Start-Sleep -Milliseconds 350}
            '3' {Invoke-AdminAction Start}
            '4' {Invoke-AdminAction Stop}
            '5' {if((Read-Host '  Remove MiniGlow and keep shared PawnIO? Y/N') -eq 'Y'){Invoke-AdminAction Uninstall}}
            'Q' {return}
        }
    }catch{Write-Host $_.Exception.Message -ForegroundColor Red;Read-Host 'Press Enter'}
}
