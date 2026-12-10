# Tum cozumu derler, testleri calistirir, API duman testini yapar.
# Cikti: Masaustu\derleme-sonucu.txt
$root = Split-Path $PSScriptRoot -Parent
$out = "$HOME\Desktop\derleme-sonucu.txt"
Set-Location $root
Get-Process AirportManagement.API, AirportManagement.Web, AirportManagement.Desktop -ErrorAction SilentlyContinue | Stop-Process -Force
"=== Derleme $(Get-Date) ===" | Out-File $out
dotnet build AirportManagementSystem.slnx *>&1 | Out-File $out -Append
# Yeni tablolar varsa migration olustur (MigrationName parametresiyle)
if ($args.Count -gt 0) {
  & "$HOME\.dotnet\tools\dotnet-ef.exe" migrations add $args[0] --project AirportManagement.Infrastructure --startup-project AirportManagement.API --output-dir Data/Migrations *>&1 | Out-File $out -Append
  dotnet build AirportManagementSystem.slnx *>&1 | Out-File $out -Append
}
dotnet test AirportManagementSystem.slnx --no-build *>&1 | Out-File $out -Append
Write-Host "Derleme ve testler bitti. API testi basliyor..."
pwsh -ExecutionPolicy Bypass -File "$PSScriptRoot\Api-Smoke-Test.ps1"
Write-Host "Tamam. Sonuc: $out ve $HOME\Desktop\api-test.txt"
