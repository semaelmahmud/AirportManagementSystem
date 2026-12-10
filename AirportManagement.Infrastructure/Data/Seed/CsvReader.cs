using System.Text;

namespace AirportManagement.Infrastructure.Data.Seed;

/// <summary>
/// RFC 4180 uyumlu küçük CSV okuyucu: tırnak içindeki virgül ve satır sonlarını,
/// "" kaçışını destekler. Harici paket gerektirmez.
/// </summary>
public static class CsvReader
{
    public static IEnumerable<string[]> Parse(TextReader reader)
    {
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        int c;
        while ((c = reader.Read()) != -1)
        {
            var ch = (char)c;
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (reader.Peek() == '"') { field.Append('"'); reader.Read(); }
                    else inQuotes = false;
                }
                else field.Append(ch);
                continue;
            }
            switch (ch)
            {
                case '"': inQuotes = true; break;
                case ',': row.Add(field.ToString()); field.Clear(); break;
                case '\r': break;
                case '\n':
                    row.Add(field.ToString()); field.Clear();
                    yield return row.ToArray(); row.Clear();
                    break;
                default: field.Append(ch); break;
            }
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            yield return row.ToArray();
        }
    }

    /// <summary>İlk satırı başlık kabul eder, her satırı sütun adı → değer sözlüğü olarak döndürür.</summary>
    public static IEnumerable<IReadOnlyDictionary<string, string>> ParseWithHeader(TextReader reader)
    {
        string[]? header = null;
        foreach (var r in Parse(reader))
        {
            if (header is null) { header = r; continue; }
            var d = new Dictionary<string, string>(header.Length, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < header.Length; i++) d[header[i]] = i < r.Length ? r[i] : string.Empty;
            yield return d;
        }
    }
}
