$ErrorActionPreference = 'Stop'

$svc = Get-Service -Name "Apple Mobile Device Service" -ErrorAction SilentlyContinue
$drv = pnputil /enum-drivers 2>$null | Select-String "netaapl64"
if ($svc -and $drv) {
    Write-Host "Apple iPhone USB-C Ethernet driver is already installed."
    exit 0
}

Write-Host "Downloading official Apple Mobile Device Support (iPhone USB-C Ethernet driver)..."
$url = "https://swcdn.apple.com/content/downloads/20/49/047-76422/qcw2a7028lr8yp4rdkrfyzkvlhi9q1gg2g/AppleMobileDeviceSupport64.msi"
$expectedHash = "b60533fb54e7bd81ffc52d99678a9cce04e58cb54a76281bd7b1309f20d360e9"
$msi = Join-Path $env:TEMP "AppleMobileDeviceSupport64.msi"

$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Invoke-WebRequest -Uri $url -OutFile $msi -UseBasicParsing

$actualHash = (Get-FileHash -Path $msi -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actualHash -ne $expectedHash) {
    Remove-Item $msi -Force -ErrorAction SilentlyContinue
    throw "Apple driver SHA-256 verification failed ($actualHash != $expectedHash)."
}

Write-Host "Installing Apple iPhone USB-C driver..."
$p = Start-Process -FilePath "msiexec.exe" -ArgumentList "/i `"$msi`" /passive /norestart" -Wait -PassThru
Remove-Item $msi -Force -ErrorAction SilentlyContinue
exit $p.ExitCode
