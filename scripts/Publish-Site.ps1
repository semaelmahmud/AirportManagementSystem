# =====================================================================
#  SİTEYİ İNTERNETE YAYINLAR (MonsterASP.NET gibi tek siteye izin veren ASP.NET barındırma)
#  Kullanım:
#     pwsh -ExecutionPolicy Bypass -File .\scripts\Publish-Site.ps1
#
#  Ne yapar?
#   1) Bilgileri SENDEN ister (parolalar ekranda görünmez, hiçbir dosyaya veya depoya yazılmaz;
#      yalnızca sunucuya yüklenen ayar dosyasına girer).
#   2) Uzak veritabanını bu bilgisayardan hazırlar: tablolar + gerçek havalimanları + örnek veriler
#      + SENİN yönetici hesabın. (Demo hesaplar ve Airport123! parolası yayında YOKTUR.)
#   3) Web sitesini "birleşik" modda derler: API aynı sitede /api altında çalışır.
#   4) Dosyaları FTP ile yükler (yükleme sırasında site kısa süre "bakımda" sayfası gösterir).
# =====================================================================
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

function Plain([Security.SecureString]$s) { [Runtime.InteropServices.Marshal]::PtrToStringUni([Runtime.InteropServices.Marshal]::SecureStringToBSTR($s)) }
function Ask([string]$q, [string]$default = "") {
    $a = Read-Host ($(if ($default) { "$q [$default]" } else { $q }))
    if ([string]::IsNullOrWhiteSpace($a)) { $default } else { $a.Trim() }
}
function Merge([System.Collections.IDictionary]$target, [System.Collections.IDictionary]$source) {
    foreach ($k in $source.Keys) {
        if ($target[$k] -is [System.Collections.IDictionary] -and $source[$k] -is [System.Collections.IDictionary]) { Merge $target[$k] $source[$k] }
        else { $target[$k] = $source[$k] }
    }
}

Write-Host "`n=== Airport Management · İnternete yayınla ===`n" -ForegroundColor Yellow

# ---------------------------------------------------------------- 1) Bilgiler
$site = Ask "Sitenin adresi (ör. airport-sema.runasp.net)"
$site = $site -replace '^https?://', '' -replace '/.*$', ''
$https = (Ask "Sitede HTTPS açıldı mı? (e/h)" "h") -match '^(e|evet|y|yes)$'
$scheme = if ($https) { "https" } else { "http" }

Write-Host "`n-- Veritabanı (panel > Databases)" -ForegroundColor Cyan
$dbServer = Ask "Sunucu (Server)"
$dbName   = Ask "Veritabanı adı"
$dbUser   = Ask "Kullanıcı adı"
$dbPass   = Plain (Read-Host "Parola" -AsSecureString)
$dbServer = $dbServer -replace '^tcp:', ''
if ($dbServer -notmatch 'public') {
    Write-Host "Uyarı: Sunucu adında 'public' yok. Bu bilgisayardan bağlanmak için panelde dışarıdan erişim (remote / public) adresi gerekir, ör. db12345.public.databaseasp.net" -ForegroundColor Yellow
}
if ($dbServer -notmatch ',') { $dbServer = "$dbServer,1433" }   # Named Pipes değil, TCP 1433 ile bağlan
$conn = "Server=tcp:$dbServer;Database=$dbName;User Id=$dbUser;Password=$dbPass;TrustServerCertificate=True;MultipleActiveResultSets=True;Encrypt=True"

Write-Host "`n-- Senin yönetici hesabın (yayındaki tek yönetici)" -ForegroundColor Cyan
$ownerName  = Ask "Ad Soyad"
$ownerEmail = Ask "E-posta"
$ownerPass  = Plain (Read-Host "Parola (en az 8 karakter, büyük/küçük harf, rakam, sembol)" -AsSecureString)

Write-Host "`n-- FTP (panel > Websites > siten > FTP)" -ForegroundColor Cyan
$ftpHost = Ask "FTP sunucusu (ör. site12345.siteasp.net)"
$ftpUser = Ask "FTP kullanıcı adı"
$ftpPass = Plain (Read-Host "FTP parolası" -AsSecureString)
$ftpDir  = Ask "Sitenin klasörü (panelde farklı yazıyorsa onu yaz)" "/wwwroot"

# Her yayında yeni, rastgele JWT imza anahtarı (64 karakter)
$jwtKey = -join ((48..57) + (65..90) + (97..122) | Get-Random -Count 64 | ForEach-Object { [char]$_ })

# ---------------------------------------------------------------- 2) Uzak veritabanını hazırla
Write-Host "`n[1/4] Uzak veritabanı hazırlanıyor (ilk seferde birkaç dakika sürer)..." -ForegroundColor Yellow
Get-Process AirportManagement.API -ErrorAction SilentlyContinue | Stop-Process -Force
dotnet build AirportManagement.API -c Release -v q | Out-Null
$envVars = @{
    ASPNETCORE_ENVIRONMENT            = "Production"
    ConnectionStrings__DefaultConnection = $conn
    Jwt__Key                          = $jwtKey
    Seed__DemoData                    = "true"
    Seed__DefaultPassword             = ""
    Seed__Owner__Email                = $ownerEmail
    Seed__Owner__FullName             = $ownerName
    Seed__Owner__Password             = $ownerPass
}
foreach ($k in $envVars.Keys) { Set-Item "env:$k" $envVars[$k] }
$logOut = Join-Path $env:TEMP "airport-init.log"; $logErr = Join-Path $env:TEMP "airport-init.err.log"
$api = Start-Process dotnet -ArgumentList "run --project AirportManagement.API -c Release --no-build --no-launch-profile --urls http://localhost:7099" -PassThru -NoNewWindow -RedirectStandardOutput $logOut -RedirectStandardError $logErr
try {
    $ok = $false
    for ($i = 0; $i -lt 120 -and -not $ok; $i++) {
        Start-Sleep 5
        if ($api.HasExited) {
            Write-Host "`n--- Hata kaydının son satırları ---" -ForegroundColor Red
            # Parola içerebilecek satırlar gizlenir
            (Get-Content $logOut, $logErr -ErrorAction SilentlyContinue | Select-Object -Last 40) -replace '(?i)(password|pwd)=[^;]*', '$1=*****' | ForEach-Object { Write-Host $_ }
            throw "Veritabanı hazırlanamadı (API kapandı). Yukarıdaki hata satırlarına bak."
        }
        try { $ok = (Invoke-WebRequest "http://localhost:7099/api/health" -UseBasicParsing -TimeoutSec 5).StatusCode -eq 200 } catch { }
        Write-Host "." -NoNewline
    }
    if (-not $ok) { throw "Veritabanı 10 dakikada hazırlanamadı." }
    Write-Host " hazır." -ForegroundColor Green
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process AirportManagement.API -ErrorAction SilentlyContinue | Stop-Process -Force
    foreach ($k in $envVars.Keys) { Remove-Item "env:$k" -ErrorAction SilentlyContinue }
}

# ---------------------------------------------------------------- 3) Web sitesini derle (birleşik mod)
Write-Host "[2/4] Web sitesi derleniyor..." -ForegroundColor Yellow
$out = Join-Path $env:TEMP "airport-publish"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish AirportManagement.Web -c Release -o $out -v q
if ($LASTEXITCODE -ne 0) { throw "Derleme başarısız." }

Write-Host "[3/4] Ayar dosyaları hazırlanıyor..." -ForegroundColor Yellow
# appsettings.json = API ayarları + Web ayarları (gizli bilgi içermez)
$settings = Get-Content AirportManagement.API\appsettings.json -Raw | ConvertFrom-Json -AsHashtable
Merge $settings (Get-Content AirportManagement.Web\appsettings.json -Raw | ConvertFrom-Json -AsHashtable)
$settings | ConvertTo-Json -Depth 20 | Set-Content (Join-Path $out "appsettings.json") -Encoding utf8
# appsettings.Production.json = yalnızca sunucuda duran gizli bilgiler ve yayın ayarları
$prod = [ordered]@{
    ConnectionStrings = @{ DefaultConnection = $conn }
    Jwt               = @{ Key = $jwtKey }
    Hosting           = @{ CombinedApi = $true; RequireHttps = $https; ShowDemoAccounts = $false }
    ApiSettings       = @{ BaseUrl = "${scheme}://$site/" }
    Seed              = @{ DemoData = $true; DefaultPassword = "" }
    Database          = @{ MigrateOnStartup = $true }
    Logging           = @{ LogLevel = @{ Default = "Warning"; "Microsoft.AspNetCore" = "Warning" } }
}
$prod | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $out "appsettings.Production.json") -Encoding utf8
New-Item -ItemType Directory -Force (Join-Path $out "App_Data\keys") | Out-Null

# ---------------------------------------------------------------- 4) FTP ile yükle
Write-Host "[4/4] Dosyalar yükleniyor (FTP)..." -ForegroundColor Yellow
$cred = New-Object System.Net.NetworkCredential($ftpUser, $ftpPass)
$base = "ftp://$ftpHost/" + $ftpDir.Trim('/')
function Ftp([string]$url, [string]$method) {
    $r = [System.Net.FtpWebRequest]::Create($url)
    $r.Credentials = $cred; $r.Method = $method; $r.UsePassive = $true; $r.UseBinary = $true; $r.KeepAlive = $false
    return $r
}
function FtpMkdir([string]$url) { try { (Ftp $url ([System.Net.WebRequestMethods+Ftp]::MakeDirectory)).GetResponse().Close() } catch { } }
function FtpPut([string]$local, [string]$url) {
    $r = Ftp $url ([System.Net.WebRequestMethods+Ftp]::UploadFile)
    $bytes = [IO.File]::ReadAllBytes($local); $r.ContentLength = $bytes.Length
    $s = $r.GetRequestStream(); $s.Write($bytes, 0, $bytes.Length); $s.Close(); $r.GetResponse().Close()
}
# Bakım sayfası: yükleme sırasında site durur, dosyalar kilitlenmez
$offline = Join-Path $env:TEMP "app_offline.htm"
'<html><body style="font-family:sans-serif;text-align:center;padding:80px;background:#050407;color:#fff"><h2>Airport Management güncelleniyor</h2><p>Birkaç dakika içinde tekrar deneyin.</p></body></html>' | Set-Content $offline -Encoding utf8
FtpPut $offline "$base/app_offline.htm"
Start-Sleep 3

$files = Get-ChildItem $out -Recurse -File
$dirs = Get-ChildItem $out -Recurse -Directory | Sort-Object { $_.FullName.Length }
foreach ($d in $dirs) { FtpMkdir ("$base/" + $d.FullName.Substring($out.Length + 1).Replace('\', '/')) }
$n = 0
foreach ($f in $files) {
    $rel = $f.FullName.Substring($out.Length + 1).Replace('\', '/')
    for ($try = 1; $try -le 3; $try++) { try { FtpPut $f.FullName "$base/$rel"; break } catch { if ($try -eq 3) { throw "Yüklenemedi: $rel ($($_.Exception.Message))" }; Start-Sleep 2 } }
    $n++; if ($n % 25 -eq 0) { Write-Host "  $n / $($files.Count)" }
}
try { (Ftp "$base/app_offline.htm" ([System.Net.WebRequestMethods+Ftp]::DeleteFile)).GetResponse().Close() } catch { }
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue

$conn = $null; $dbPass = $null; $ownerPass = $null; $ftpPass = $null; $jwtKey = $null
Write-Host "`nYayında: ${scheme}://$site" -ForegroundColor Green
Write-Host "Yönetim girişi: ${scheme}://$site/yonetim/giris  ($ownerEmail)" -ForegroundColor Green
Write-Host "İlk açılış 30-60 sn sürebilir (sunucu uygulamayı başlatıyor)."
if (-not $https) { Write-Host "HTTPS açılınca bu betiği tekrar çalıştır ve 'e' de; telefona uygulama olarak yükleme HTTPS ister." -ForegroundColor Yellow }
