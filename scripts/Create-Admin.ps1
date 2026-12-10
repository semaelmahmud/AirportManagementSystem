# =====================================================================
#  Kendi yönetici (Administrator) hesabını oluşturur.
#  Kullanım (API çalışırken):
#     pwsh -ExecutionPolicy Bypass -File .\scripts\Create-Admin.ps1
#  - Ad, e-posta ve parolayı SEN yazarsın (parola ekranda görünmez).
#  - Hesap, API'nin kendi kullanıcı yönetimi uç noktasıyla (POST api/users) açılır;
#    veritabanına doğrudan yazılmaz, parola sunucuda hash'lenir.
#  - İstersen sonunda demo yönetici hesabı (admin@airport.local) pasif yapılır.
# =====================================================================
param(
    [string]$Api = "https://localhost:7001",
    [string]$DemoAdmin = "admin@airport.local",
    [string]$DemoPassword = "Airport123!"   # projenin seed verisindeki demo parola
)

$ErrorActionPreference = "Stop"
function Fail($msg) { Write-Host "HATA: $msg" -ForegroundColor Red; exit 1 }
function ApiError($err) {
    try {
        $p = $err.ErrorDetails.Message | ConvertFrom-Json
        if ($p.errors) { return ($p.errors.PSObject.Properties | ForEach-Object { $_.Value }) -join " " }
        if ($p.detail) { return $p.detail }
        return $p.title
    } catch { return $err.Exception.Message }
}

Write-Host "`n=== Airport Management · Yönetici hesabı oluştur ===`n" -ForegroundColor Yellow

# 1) API açık mı?
try { Invoke-RestMethod "$Api/api/health" -SkipCertificateCheck | Out-Null }
catch { Fail "API'ye ulaşılamadı ($Api). Önce scripts\Start-All.ps1 ile başlat." }

# 2) Bilgileri al
$fullName = Read-Host "Ad Soyad"
$email    = Read-Host "E-posta"
$pass1    = Read-Host "Parola (en az 8 karakter, büyük/küçük harf, rakam, sembol)" -AsSecureString
$pass2    = Read-Host "Parola (tekrar)" -AsSecureString
$plain1 = [Runtime.InteropServices.Marshal]::PtrToStringUni([Runtime.InteropServices.Marshal]::SecureStringToBSTR($pass1))
$plain2 = [Runtime.InteropServices.Marshal]::PtrToStringUni([Runtime.InteropServices.Marshal]::SecureStringToBSTR($pass2))
if ($plain1 -ne $plain2) { Fail "Parolalar eşleşmiyor." }
if ([string]::IsNullOrWhiteSpace($fullName) -or [string]::IsNullOrWhiteSpace($email)) { Fail "Ad ve e-posta zorunludur." }

# 3) Demo yöneticiyle oturum aç (yeni yönetici yalnızca bir yönetici tarafından oluşturulabilir)
try {
    $login = Invoke-RestMethod "$Api/api/auth/login" -Method Post -SkipCertificateCheck -ContentType "application/json" `
        -Body (@{ email = $DemoAdmin; password = $DemoPassword } | ConvertTo-Json)
} catch { Fail "Demo yönetici ile giriş yapılamadı: $(ApiError $_)" }
$headers = @{ Authorization = "Bearer $($login.accessToken)" }

# 4) Hesabı oluştur (Administrator rolü)
try {
    $user = Invoke-RestMethod "$Api/api/users" -Method Post -Headers $headers -SkipCertificateCheck -ContentType "application/json; charset=utf-8" `
        -Body ([Text.Encoding]::UTF8.GetBytes((@{ email = $email.Trim(); fullName = $fullName.Trim(); password = $plain1; roles = @("Administrator") } | ConvertTo-Json)))
} catch { Fail "Hesap oluşturulamadı: $(ApiError $_)" }
finally { $plain1 = $null; $plain2 = $null }

Write-Host "`nHesap oluşturuldu: $($user.fullName) <$($user.email)> · rol: Administrator" -ForegroundColor Green

# 5) Doğrulama: yeni hesapla giriş
try {
    $me = Invoke-RestMethod "$Api/api/auth/login" -Method Post -SkipCertificateCheck -ContentType "application/json" `
        -Body (@{ email = $email.Trim(); password = [Runtime.InteropServices.Marshal]::PtrToStringUni([Runtime.InteropServices.Marshal]::SecureStringToBSTR($pass1)) } | ConvertTo-Json)
    Write-Host "Giriş testi başarılı. Web sitesine ve masaüstü uygulamasına bu hesapla girebilirsin." -ForegroundColor Green
} catch { Write-Host "Uyarı: giriş testi başarısız: $(ApiError $_)" -ForegroundColor Yellow }

# 6) İsteğe bağlı: demo yöneticiyi pasif yap
$answer = Read-Host "`nDemo yönetici hesabı ($DemoAdmin) pasif yapılsın mı? Sunumda demo hesabını göstermeyeceksen önerilir. (e/h)"
if ($answer -match '^(e|evet|y|yes)$') {
    $myHeaders = @{ Authorization = "Bearer $($me.accessToken)" }
    $all = Invoke-RestMethod "$Api/api/users" -Headers $myHeaders -SkipCertificateCheck
    $list = if ($all -is [array]) { $all } elseif ($null -ne $all.items) { $all.items } else { @($all) }
    $demo = @($list) | Where-Object { "$($_.email)".ToLowerInvariant() -eq $DemoAdmin.ToLowerInvariant() } | Select-Object -First 1
    if (-not $demo) { Write-Host "Demo yönetici hesabı listede bulunamadı ($($list.Count) kullanıcı). Panelden kapatabilirsin: Yönetim > Kullanıcılar." -ForegroundColor Yellow }
    elseif (-not $demo.isActive) { Write-Host "Demo yönetici zaten pasif." -ForegroundColor Green }
    else {
        Invoke-RestMethod "$Api/api/users/$($demo.id)/active" -Method Put -Headers $myHeaders -SkipCertificateCheck -ContentType "application/json" `
            -Body (@{ isActive = $false } | ConvertTo-Json) | Out-Null
        Write-Host "Demo yönetici pasif yapıldı. Geri açmak için: Yönetim > Kullanıcılar > Aktif / pasif yap." -ForegroundColor Green
    }
}
Write-Host ""
