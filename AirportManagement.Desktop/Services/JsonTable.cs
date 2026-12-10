using System.Data;
using System.Globalization;
using System.Text.Json;

namespace AirportManagement.Desktop.Services;

/// <summary>
/// API'den gelen JSON listesini DevExpress GridControl'ün doğrudan gösterebileceği DataTable'a çevirir.
/// Böylece her ekran için ayrı model sınıfı yazmadan; sıralama, gruplama, filtreleme ve Excel'e aktarma
/// özelliklerinin tamamı tüm modüllerde çalışır. Sütun başlıkları Türkçeye çevrilir, enum değerleri okunur hale getirilir.
/// </summary>
public static class JsonTable
{
    public const string KeyProperty = "json-key";
    public const string HiddenProperty = "hidden";

    public static DataTable From(JsonElement json)
    {
        var arr = json.ValueKind == JsonValueKind.Object && json.TryGetProperty("items", out var items) ? items : json;
        var table = new DataTable();
        if (arr.ValueKind != JsonValueKind.Array) return table;
        var rows = arr.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList();

        // 1) Sütunları ve türlerini belirle (iç içe listeler/nesneler tabloya alınmaz)
        var keys = new List<string>();
        var types = new Dictionary<string, Type>();
        foreach (var row in rows)
            foreach (var p in row.EnumerateObject())
            {
                if (p.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object) continue;
                if (!keys.Contains(p.Name)) keys.Add(p.Name);
                if (!types.ContainsKey(p.Name) && p.Value.ValueKind != JsonValueKind.Null) types[p.Name] = TypeOf(p.Value);
            }
        foreach (var k in keys)
        {
            // Sütun adı = JSON alanı (FieldName güvenli kalsın), Caption = Türkçe başlık
            var col = table.Columns.Add(k, types.GetValueOrDefault(k, typeof(string)));
            col.Caption = Caption(k);
            col.ExtendedProperties[KeyProperty] = k;
            col.ExtendedProperties[HiddenProperty] = IsHidden(k);
        }

        // 2) Satırları doldur
        foreach (var row in rows)
        {
            var dr = table.NewRow();
            foreach (DataColumn col in table.Columns)
                if (row.TryGetProperty((string)col.ExtendedProperties[KeyProperty]!, out var v)) dr[col] = ValueOf(v, col.DataType);
            table.Rows.Add(dr);
        }
        return table;
    }

    /// <summary>Satırdan JSON adına göre değer okur (ör. "id", "pnrCode").</summary>
    public static object? Get(DataRowView? row, string jsonKey)
    {
        var col = row?.Row.Table.Columns[jsonKey];
        return col is null || row!.Row[col] is DBNull ? null : row.Row[col];
    }

    private static Type TypeOf(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.Number => v.TryGetInt64(out _) ? typeof(long) : typeof(decimal),
        JsonValueKind.True or JsonValueKind.False => typeof(bool),
        JsonValueKind.String when LooksLikeDate(v.GetString()) => typeof(DateTime),
        _ => typeof(string)
    };

    private static bool LooksLikeDate(string? s) =>
        s is { Length: >= 10 } && s[4] == '-' && s[7] == '-' && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _);

    private static object ValueOf(JsonElement v, Type type)
    {
        try
        {
            if (v.ValueKind == JsonValueKind.Null) return DBNull.Value;
            if (type == typeof(long)) return v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var l) ? l : DBNull.Value;
            if (type == typeof(decimal)) return v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : DBNull.Value;
            if (type == typeof(bool)) return v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : DBNull.Value;
            if (type == typeof(DateTime)) return DateTime.TryParse(v.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? (d.Kind == DateTimeKind.Utc ? d.ToLocalTime() : d) : DBNull.Value;
            var s = v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ToString();
            return EnumText.TryGetValue(s, out var tr) ? tr : s;
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException) { return DBNull.Value; }
    }

    private static bool IsHidden(string key) =>
        (key.EndsWith("Id", StringComparison.Ordinal) && key != "id") || key is "passwordHash" or "visitorHash" or "userAgent";

    private static string Caption(string key) => Captions.TryGetValue(key, out var c) ? c : Humanize(key);

    private static string Humanize(string key)
    {
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < key.Length; i++)
        {
            if (i > 0 && char.IsUpper(key[i])) sb.Append(' ');
            sb.Append(i == 0 ? char.ToUpperInvariant(key[i]) : key[i]);
        }
        return sb.ToString();
    }

    /// <summary>JSON alan adı → Türkçe sütun başlığı.</summary>
    private static readonly Dictionary<string, string> Captions = new(StringComparer.Ordinal)
    {
        ["id"] = "No", ["flightNumber"] = "Uçuş", ["airline"] = "Havayolu", ["registrationNumber"] = "Tescil", ["manufacturer"] = "Üretici", ["model"] = "Model", ["departureAirportCode"] = "Kalkış", ["departureCity"] = "Kalkış şehri",
        ["arrivalAirportCode"] = "Varış", ["arrivalCity"] = "Varış şehri", ["scheduledDeparture"] = "Planlanan kalkış", ["scheduledArrival"] = "Planlanan varış",
        ["actualDeparture"] = "Gerçek kalkış", ["actualArrival"] = "Gerçek varış", ["aircraftRegistration"] = "Tescil", ["aircraftModel"] = "Uçak",
        ["gateNumber"] = "Kapı", ["terminalCode"] = "Terminal", ["status"] = "Durum", ["delayMinutes"] = "Gecikme (dk)", ["delayReason"] = "Gecikme nedeni",
        ["basePrice"] = "Taban fiyat", ["availableSeats"] = "Boş koltuk", ["totalSeats"] = "Koltuk", ["durationMinutes"] = "Süre (dk)",
        ["pnrCode"] = "PNR", ["passengerName"] = "Yolcu", ["passengerEmail"] = "Yolcu e-posta", ["route"] = "Güzergâh", ["reservationDate"] = "Rezervasyon tarihi",
        ["totalAmount"] = "Toplam", ["paidAmount"] = "Ödenen", ["outstandingAmount"] = "Kalan", ["notes"] = "Not", ["currency"] = "Para birimi",
        ["firstName"] = "Ad", ["lastName"] = "Soyad", ["fullName"] = "Ad soyad", ["email"] = "E-posta", ["phoneNumber"] = "Telefon", ["phone"] = "Telefon",
        ["nationality"] = "Uyruk", ["passportNumber"] = "Pasaport", ["dateOfBirth"] = "Doğum tarihi", ["gender"] = "Cinsiyet", ["loyaltyPoints"] = "Puan",
        ["amount"] = "Tutar", ["refundedAmount"] = "İade", ["method"] = "Yöntem", ["paymentMethod"] = "Yöntem", ["transactionId"] = "İşlem no",
        ["paymentDate"] = "Ödeme tarihi", ["cardLast4"] = "Kart", ["trackingNumber"] = "Takip no", ["weightKg"] = "Ağırlık (kg)", ["description"] = "Açıklama",
        ["currentLocation"] = "Konum", ["location"] = "Konum", ["lastUpdated"] = "Son güncelleme", ["ticketNumber"] = "Bilet no",
        ["employeeNumber"] = "Sicil", ["position"] = "Pozisyon", ["hireDate"] = "İşe giriş", ["salary"] = "Maaş", ["departmentName"] = "Departman",
        ["checkType"] = "Kontrol", ["checkTime"] = "Zaman", ["result"] = "Sonuç", ["checkpoint"] = "Nokta", ["employeeName"] = "Personel",
        ["baggageTrackingNumber"] = "Bagaj", ["referenceCode"] = "Referans", ["type"] = "Tür", ["category"] = "Kategori", ["color"] = "Renk",
        ["reportedAt"] = "Bildirildi", ["storageLocation"] = "Depo", ["returnedAt"] = "Teslim", ["claimCount"] = "Talep",
        ["userName"] = "Kullanıcı", ["action"] = "İşlem", ["entityName"] = "Varlık", ["entityId"] = "Kayıt", ["details"] = "Ayrıntı", ["ipAddress"] = "IP",
        ["timestamp"] = "Zaman", ["isActive"] = "Aktif", ["lastLoginAt"] = "Son giriş", ["createdAt"] = "Oluşturuldu", ["title"] = "Başlık",
        ["message"] = "Mesaj", ["isRead"] = "Okundu", ["rating"] = "Puan", ["comment"] = "Yorum", ["authorName"] = "Yazan", ["authorEmail"] = "E-posta",
        ["language"] = "Dil", ["moderatedAt"] = "Denetlendi", ["moderatorNote"] = "Moderatör notu", ["referenceNumber"] = "Referans", ["subject"] = "Konu",
        ["name"] = "Ad", ["response"] = "Yanıt", ["respondedAt"] = "Yanıtlandı", ["respondedBy"] = "Yanıtlayan", ["path"] = "Sayfa", ["device"] = "Cihaz",
        ["referrer"] = "Kaynak", ["userEmail"] = "Kullanıcı e-posta", ["callsign"] = "Çağrı kodu", ["originCountry"] = "Ülke", ["latitude"] = "Enlem",
        ["longitude"] = "Boylam", ["altitudeM"] = "İrtifa (m)", ["velocityKmh"] = "Hız (km/s)", ["headingDeg"] = "Yön (°)", ["onGround"] = "Yerde",
        ["icao24"] = "ICAO24", ["seatNumber"] = "Koltuk", ["seatClass"] = "Sınıf", ["price"] = "Fiyat"
    };

    /// <summary>Enum değerleri (API metin olarak gönderir) → Türkçe.</summary>
    private static readonly Dictionary<string, string> EnumText = new(StringComparer.Ordinal)
    {
        ["Planned"] = "Planlandı", ["Scheduled"] = "Zamanında", ["Boarding"] = "Biniş", ["Departed"] = "Kalktı", ["Arrived"] = "İndi", ["Delayed"] = "Gecikmeli",
        ["Cancelled"] = "İptal", ["Registered"] = "Kaydedildi", ["CheckedIn"] = "Check-in", ["SecurityChecked"] = "Güvenlikten geçti", ["Loaded"] = "Yüklendi",
        ["InTransit"] = "Yolda", ["Delivered"] = "Teslim edildi", ["Lost"] = "Kayıp", ["Damaged"] = "Hasarlı", ["Pending"] = "Bekliyor", ["Confirmed"] = "Onaylı",
        ["Completed"] = "Tamamlandı", ["Approved"] = "Yayında", ["Rejected"] = "Reddedildi", ["Suggestion"] = "Öneri", ["Complaint"] = "Şikayet",
        ["Thanks"] = "Teşekkür", ["Question"] = "Soru", ["New"] = "Yeni", ["InProgress"] = "İnceleniyor", ["Resolved"] = "Çözüldü", ["Closed"] = "Kapandı",
        ["Visit"] = "Ziyaret", ["Login"] = "Giriş", ["LoginFailed"] = "Hatalı giriş", ["Register"] = "Kayıt", ["Logout"] = "Çıkış", ["Open"] = "Açık",
        ["Matched"] = "Eşleşti", ["Claimed"] = "Talep var", ["Returned"] = "Teslim edildi", ["Disposed"] = "İmha", ["Refunded"] = "İade edildi",
        ["PartiallyRefunded"] = "Kısmi iade", ["Failed"] = "Başarısız", ["Passed"] = "Geçti", ["Flagged"] = "İşaretlendi", ["Active"] = "Aktif",
        ["OnLeave"] = "İzinde", ["Terminated"] = "Ayrıldı", ["CreditCard"] = "Kredi kartı", ["Cash"] = "Nakit", ["BankTransfer"] = "Havale"
    };
}
