# API ve web sitesini ayri pencerelerde baslatir, tarayicida siteyi acar.
#   API     : https://localhost:7001/swagger
#   Web     : https://localhost:7002
$root = Split-Path $PSScriptRoot -Parent
Get-Process AirportManagement.API, AirportManagement.Web -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Host "API baslatiliyor (yeni pencere: Airport API)..." -ForegroundColor Yellow
Start-Process pwsh -ArgumentList "-NoExit", "-Command", "Set-Location '$root'; `$Host.UI.RawUI.WindowTitle='Airport API'; dotnet run --project AirportManagement.API --launch-profile https"
Start-Sleep 12
Write-Host "Web sitesi baslatiliyor (yeni pencere: Airport Web)..." -ForegroundColor Yellow
Start-Process pwsh -ArgumentList "-NoExit", "-Command", "Set-Location '$root'; `$Host.UI.RawUI.WindowTitle='Airport Web'; dotnet run --project AirportManagement.Web --launch-profile https"
Start-Sleep 12
Start-Process "https://localhost:7002"
Write-Host ""
Write-Host "Hazir. Site:            https://localhost:7002" -ForegroundColor Green
Write-Host "Yonetim girisi:        https://localhost:7002/yonetim/giris" -ForegroundColor Green
Write-Host "API (Swagger):         https://localhost:7001/swagger" -ForegroundColor Green
Write-Host "Personel uygulamasi:   Masaustu\AirportPersonel\AirportManagement.Desktop.exe" -ForegroundColor Green
Write-Host "Kapatmak icin 'Airport API' ve 'Airport Web' pencerelerini kapat."
