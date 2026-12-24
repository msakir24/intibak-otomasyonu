$ErrorActionPreference = 'Stop'

$projectFile = Join-Path $PSScriptRoot 'src\Intibak.Web\Intibak.Web.csproj'
$url = 'http://localhost:5148'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error '.NET SDK (dotnet) bulunamadı. .NET SDK kurulumunu kontrol edin.'
    Read-Host 'Kapatmak için Enter'
    exit 1
}

if (-not (Test-Path -LiteralPath $projectFile)) {
    Write-Error "Web projesi bulunamadı: $projectFile"
    Read-Host 'Kapatmak için Enter'
    exit 1
}

Write-Host 'İntibak Otomasyonu başlatılıyor...' -ForegroundColor Cyan
Write-Host "Adres: $url"
Write-Host 'Uygulamayı durdurmak için bu pencerede Ctrl+C kullanın.'

$browserJob = Start-Job -ArgumentList $url -ScriptBlock {
    param($targetUrl)

    for ($attempt = 0; $attempt -lt 90; $attempt++) {
        $client = $null
        try {
            $client = [System.Net.Sockets.TcpClient]::new()
            $client.Connect('127.0.0.1', 5148)
            if ($client.Connected) {
                Start-Process $targetUrl
                return
            }
        } catch {
            Start-Sleep -Seconds 1
        } finally {
            if ($client) { $client.Dispose() }
        }
    }
}

try {
    & dotnet run --project $projectFile --launch-profile http
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Uygulama hata koduyla kapandı: $LASTEXITCODE" -ForegroundColor Red
    }
} finally {
    Stop-Job $browserJob -ErrorAction SilentlyContinue
    Remove-Job $browserJob -Force -ErrorAction SilentlyContinue
}

Read-Host 'Kapatmak için Enter'
