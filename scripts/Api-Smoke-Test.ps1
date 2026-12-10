# Airport Management System - API duman testi
# API'yi baslatir, veritabanini olusturur (migration + demo veri), temel uc noktalari dener
# ve sonucu Masaustu\api-test.txt dosyasina yazar.
$ErrorActionPreference = 'Continue'
# Not: Gelistirme sertifikasi guvenilir degilse -SkipCertificateCheck ile test edilir.
# Tarayicida Swagger icin bir kez: dotnet dev-certs https --trust
$root = Split-Path $PSScriptRoot -Parent
$out  = "$HOME\Desktop\api-test.txt"
$base = 'https://localhost:7001'   # HTTP istekleri HTTPS'e yönlendirilir (UseHttpsRedirection)
"=== API duman testi $(Get-Date) ===" | Out-File $out

$api = Start-Process dotnet -ArgumentList "run --project `"$root\AirportManagement.API`" --launch-profile https" `
  -PassThru -WindowStyle Minimized -RedirectStandardOutput "$HOME\Desktop\api-log.txt" -RedirectStandardError "$HOME\Desktop\api-err.txt"

function Log($t) { $t | Out-File $out -Append; Write-Host $t }

$ok = $false
for ($i = 0; $i -lt 90; $i++) {
  Start-Sleep 2
  try { $h = Invoke-WebRequest "$base/health" -SkipCertificateCheck -UseBasicParsing -TimeoutSec 3; if ($h.StatusCode -eq 200) { $ok = $true; break } } catch {}
}
if (-not $ok) { Log "HATA: API 180 sn icinde ayaga kalkmadi. api-log.txt / api-err.txt dosyalarina bakin."; Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue; exit 1 }
Log "OK  /health -> 200"

function Try-Call($name, [scriptblock]$sb) {
  try { $r = & $sb; Log "OK  $name -> $($r | ConvertTo-Json -Depth 3 -Compress | ForEach-Object { $_.Substring(0, [Math]::Min(400, $_.Length)) })" }
  catch { Log "ERR $name -> $($_.Exception.Message) $($_.ErrorDetails.Message)" }
}

$login = $null
try {
  $login = Invoke-RestMethod -SkipCertificateCheck "$base/api/auth/login" -Method Post -ContentType 'application/json' `
    -Body (@{ email = 'admin@airport.local'; password = 'Airport123!' } | ConvertTo-Json)
  Log "OK  login admin -> rol: $($login.user.roles -join ',')"
} catch { Log "ERR login -> $($_.Exception.Message) $($_.ErrorDetails.Message)" }

$hdr = @{}
if ($login) { $hdr = @{ Authorization = "Bearer $($login.accessToken)" } }

Try-Call 'auth/me'          { Invoke-RestMethod -SkipCertificateCheck "$base/api/auth/me" -Headers $hdr }
Try-Call 'flights'          { Invoke-RestMethod -SkipCertificateCheck "$base/api/flights?pageSize=3" -Headers $hdr }
Try-Call 'airports'         { Invoke-RestMethod -SkipCertificateCheck "$base/api/airports" -Headers $hdr }
Try-Call 'dashboard'        { Invoke-RestMethod -SkipCertificateCheck "$base/api/dashboard" -Headers $hdr }
Try-Call 'baggage list'     { Invoke-RestMethod -SkipCertificateCheck "$base/api/baggage?pageSize=2" -Headers $hdr }
Try-Call 'employees'        { Invoke-RestMethod -SkipCertificateCheck "$base/api/employees?pageSize=2" -Headers $hdr }
Try-Call 'audit-logs'       { Invoke-RestMethod -SkipCertificateCheck "$base/api/auditlogs?pageSize=2" -Headers $hdr }
Try-Call 'havalimani sayisi' { (Invoke-RestMethod -SkipCertificateCheck "$base/api/airports").Count }
Try-Call 'havalimani ara: seoul' { $j = (Invoke-WebRequest -SkipCertificateCheck "$base/api/airports?q=seoul&take=3").Content; $j.Substring(0, [Math]::Min(300, $j.Length)) }
Try-Call 'havalimani ara: ICN' { $j = (Invoke-WebRequest -SkipCertificateCheck "$base/api/airports?q=ICN&take=2").Content; $j.Substring(0, [Math]::Min(200, $j.Length)) }
Try-Call 'mesafe IST-ICN' { Invoke-RestMethod -SkipCertificateCheck "$base/api/airports/distance?from=IST&to=ICN" }
Try-Call 'doviz kurlari' { $r = Invoke-RestMethod -SkipCertificateCheck "$base/api/currencies"; "$($r.rateDate) $($r.source): " + (($r.rates | Select-Object -First 6 | ForEach-Object { "$($_.code)=$($_.rateToTry)" }) -join ' ') }
Try-Call 'cevir 4250 TRY->EUR' { Invoke-RestMethod -SkipCertificateCheck "$base/api/currencies/convert?amount=4250&from=TRY&to=EUR" }
Try-Call 'dil: en-GB' { Invoke-RestMethod -SkipCertificateCheck "$base/api/settings/branding" -Headers @{ 'Accept-Language'='en-GB' } | Select-Object supportedCultures }
$d = (Get-Date).AddDays(3).ToString('yyyy-MM-dd')
Try-Call "yolculuk IST-JFK $d" { $r = Invoke-RestMethod -SkipCertificateCheck "$base/api/flights/itineraries?from=IST&to=JFK&date=$d"; "$($r.Count) secenek; ilk: " + ($r[0].segments | ForEach-Object { "$($_.flightNumber) $($_.route)" }) -join ' + ' }
Try-Call "aktarmali CDG-ICN $d" { $r = Invoke-RestMethod -SkipCertificateCheck "$base/api/flights/itineraries?from=CDG&to=ICN&date=$d"; "$($r.Count) secenek; ilk aktarma: $($r[0].connectionAirport) $($r[0].layoverMinutes) dk, $($r[0].totalPrice) TRY" }
Try-Call 'e-bilet PDF (K7QX2M / Yilmaz)' { Invoke-WebRequest -SkipCertificateCheck "$base/api/reservations/pnr/K7QX2M/eticket.pdf?lastName=Y%C4%B1lmaz" -OutFile "$HOME\Desktop\e-bilet-K7QX2M.pdf"; "Masaustu\e-bilet-K7QX2M.pdf " + (Get-Item "$HOME\Desktop\e-bilet-K7QX2M.pdf").Length + " bayt" }
Try-Call 'rapor PDF (gunluk)' { Invoke-WebRequest -SkipCertificateCheck "$base/api/reports/export/daily?format=pdf" -Headers $hdr -OutFile "$HOME\Desktop\gunluk-rapor.pdf"; (Get-Item "$HOME\Desktop\gunluk-rapor.pdf").Length }
Try-Call 'rapor Excel (rezervasyon)' { Invoke-WebRequest -SkipCertificateCheck "$base/api/reports/export/reservations?format=xlsx" -Headers $hdr -OutFile "$HOME\Desktop\rezervasyon-raporu.xlsx"; (Get-Item "$HOME\Desktop\rezervasyon-raporu.xlsx").Length }
Try-Call 'GERCEK hava sahasi (OpenSky)' { $r = Invoke-RestMethod -SkipCertificateCheck "$base/api/live/airspace?airport=IST&radiusKm=150"; "kaynak=$($r.source) ulasildi=$($r.available) ucak=$($r.count) ilk: $(($r.aircraft | Select-Object -First 3 | ForEach-Object { "$($_.callsign) $($_.airline) $([int]$_.altitudeM)m" }) -join ', ') $($r.message)" }
Try-Call 'GERCEK ucus listesi (OpenSky)' { $r = Invoke-RestMethod -SkipCertificateCheck "$base/api/live/board?airport=IST"; "ulasildi=$($r.available) kalkis=$($r.departures.Count) varis=$($r.arrivals.Count) ornek: $(($r.departures | Select-Object -First 2 | ForEach-Object { "$($_.callsign)->$($_.toIata)" }) -join ', ') $($r.message)" }
Try-Call 'asistan (AI/SSS)' { $r = Invoke-RestMethod -SkipCertificateCheck "$base/api/assistant/chat" -Method Post -ContentType 'application/json' -Body (@{ messages = @(@{ role = 'user'; content = 'Check-in ne zaman açılır?' }); language = 'tr' } | ConvertTo-Json -Depth 4); "kaynak=$($r.source): $($r.reply.Substring(0, [Math]::Min(120, $r.reply.Length)))" }
Try-Call 'degerlendirme gonder' { (Invoke-RestMethod -SkipCertificateCheck "$base/api/reviews" -Method Post -ContentType 'application/json' -Body (@{ rating = 5; title = 'Harika deneyim'; comment = 'Check-in cok hizli ve personel ilgiliydi.'; category = 'Check-in'; authorName = 'Test Yolcu' } | ConvertTo-Json)).status }
Try-Call 'oneri/sikayet gonder' { (Invoke-RestMethod -SkipCertificateCheck "$base/api/feedback" -Method Post -ContentType 'application/json' -Body (@{ type = 'Suggestion'; subject = 'Daha fazla priz'; message = 'Bekleme salonlarina daha fazla sarj prizi eklenebilir.'; name = 'Test Yolcu'; email = 'test@example.com'; acceptPrivacyPolicy = $true } | ConvertTo-Json)).referenceNumber }
Try-Call 'ziyaret kaydi' { Invoke-WebRequest -SkipCertificateCheck "$base/api/activity/visit" -Method Post -ContentType 'application/json' -Body (@{ path = '/test'; userAgent = 'SmokeTest' } | ConvertTo-Json) | Select-Object -ExpandProperty StatusCode }
Try-Call 'yonetici: etkinlik ozeti' { $r = Invoke-RestMethod -SkipCertificateCheck "$base/api/activity/stats" -Headers $hdr; "ziyaret=$($r.visitsToday) giris=$($r.loginsToday) hatali=$($r.failedLoginsToday)" }
Try-Call 'yonetici: bildirimler' { $r = Invoke-RestMethod -SkipCertificateCheck "$base/api/notifications?unreadOnly=true" -Headers $hdr; "$($r.Count) okunmamis; ilk: $($r[0].title)" }
Try-Call 'branding (anon)'  { Invoke-RestMethod -SkipCertificateCheck "$base/api/settings/branding" }
Try-Call 'yetkisiz (401 beklenir)' { Invoke-RestMethod -SkipCertificateCheck "$base/api/employees" }
Try-Call 'yanlis sifre (401 beklenir)' { Invoke-RestMethod -SkipCertificateCheck "$base/api/auth/login" -Method Post -ContentType 'application/json' -Body (@{ email='admin@airport.local'; password='yanlis' } | ConvertTo-Json) }

Log "=== Bitti. API calismaya devam ediyor: https://localhost:7001/swagger ==="
Log "Durdurmak icin: Stop-Process -Id $($api.Id)"
