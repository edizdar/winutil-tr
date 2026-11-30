function Invoke-WPFPanelAutologin {
    try {
        $curProto = [Net.ServicePointManager]::SecurityProtocol
        if ($curProto -ne [Net.SecurityProtocolType]::SystemDefault) {
            [Net.ServicePointManager]::SecurityProtocol = ($curProto -bor [Net.SecurityProtocolType]::Tls12)
        }
    } catch {}
    $autologonPath = Join-Path $sync.winutildir "autologin.exe"
    Invoke-WebRequest -Uri https://live.sysinternals.com/Autologon.exe -OutFile $autologonPath -UseBasicParsing -TimeoutSec 30
    Start-Process -FilePath $autologonPath -ArgumentList /accepteula
}
