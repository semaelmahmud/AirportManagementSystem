# =====================================================================
#  Veritabanını SİLİP yeniden kurar (yeni örnek verilerle), sonra derleme + test + API testi yapar.
#  Kullanım:
#     pwsh -ExecutionPolicy Bypass -File .\scripts\Reset-Database.ps1 [MigrationAdi]
#  - MigrationAdi verilirse önce yeni migration oluşturulur (ör. RealAirlines).
#  - DİKKAT: Veritabanındaki tüm kayıtlar (sonradan açtığın hesaplar dahil) silinir.
#    Bitince kendi yönetici hesabını tekrar açmak için: .\scripts\Create-Admin.ps1
# =====================================================================
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

Write-Host "`nBu işlem AirportManagement veritabanını tamamen silip örnek verilerle yeniden oluşturur." -ForegroundColor Yellow
$answer = Read-Host "Devam edilsin mi? (e/h)"
if ($answer -notmatch '^(e|evet|y|yes)$') { Write-Host "İptal edildi."; exit 0 }

Get-Process AirportManagement.API, AirportManagement.Web, AirportManagement.Desktop -ErrorAction SilentlyContinue | Stop-Process -Force
$ef = "$HOME\.dotnet\tools\dotnet-ef.exe"

Write-Host "Derleniyor..."
dotnet build AirportManagementSystem.slnx -v q | Out-Null
Write-Host "Veritabanı siliniyor..."
& $ef database drop --force --project AirportManagement.Infrastructure --startup-project AirportManagement.API

# Derleme + (varsa) migration + testler + API duman testi. API açılırken veritabanı yeniden oluşturulur ve örnek veriler yüklenir.
pwsh -ExecutionPolicy Bypass -File "$PSScriptRoot\Build-All.ps1" @args

Write-Host "`nŞimdi kendi yönetici hesabını açabilirsin:  pwsh -ExecutionPolicy Bypass -File .\scripts\Create-Admin.ps1" -ForegroundColor Green
