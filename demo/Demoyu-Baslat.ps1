$ErrorActionPreference = 'Stop'
$uygulama = Join-Path $PSScriptRoot 'Uygulama'
$exe = Join-Path $uygulama 'Intibak.Web.exe'
$adres = 'http://127.0.0.1:5159'

if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    throw 'Demo dosyalari eksik. ZIP dosyasini tamamen ayiklayin.'
}

try { $mevcut = Invoke-WebRequest "$adres/Demo/Posta" -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop } catch { $mevcut = $null }
if ($mevcut -and $mevcut.Content -match 'Demo posta kutusu') {
    Start-Process $adres
    Start-Process "$adres/Demo/Posta"
    exit 0
}

$localDb = Get-Command SqlLocalDB.exe -ErrorAction SilentlyContinue
if (-not $localDb) {
    $localDb = Get-ChildItem -Path "$env:ProgramFiles\Microsoft SQL Server\*\Tools\Binn\SqlLocalDB.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
}
if (-not $localDb) {
    throw 'SQL Server Express LocalDB bulunamadi. Once Microsoft SQL Server Express LocalDB kurun.'
}
$localDbExe = if ($localDb.Source) { $localDb.Source } else { $localDb.FullName }
if ((& $localDbExe info) -notcontains 'IntibakDemo') {
    & $localDbExe create IntibakDemo
    if ($LASTEXITCODE -ne 0) { throw 'Demo SQL LocalDB ornegi olusturulamadi.' }
}
& $localDbExe start IntibakDemo
if ($LASTEXITCODE -ne 0) { throw 'Demo SQL LocalDB ornegi baslatilamadi.' }

$env:ASPNETCORE_ENVIRONMENT = 'Demo'
$env:DOTNET_ENVIRONMENT = 'Demo'
Write-Host "Demo: $adres"
Write-Host "Posta kutusu: $adres/Demo/Posta"
Write-Host 'Ilk acilista sentetik veriler hazirlanir. Kapatmak icin Ctrl+C kullanin.'

$tarayici = Start-Job -ArgumentList $adres -ScriptBlock {
    param($demoAdresi)
    for ($deneme = 0; $deneme -lt 120; $deneme++) {
        try {
            $yanit = Invoke-WebRequest "$demoAdresi/Demo/Posta" -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop
            if ($yanit.Content -match 'Demo posta kutusu') {
                Start-Process $demoAdresi
                Start-Process "$demoAdresi/Demo/Posta"
                return
            }
        } catch {}
        Start-Sleep -Seconds 1
    }
}
Push-Location -LiteralPath $uygulama
try {
    & $exe
    exit $LASTEXITCODE
} finally {
    Pop-Location
    Stop-Job $tarayici -ErrorAction SilentlyContinue
    Remove-Job $tarayici -Force -ErrorAction SilentlyContinue
}
