using System.Globalization;
using DroneMissionManager.Common;
using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

public sealed record ImportResult(IReadOnlyList<FlightLog> Logs, IReadOnlyList<string> Errors, int Rows)
{
    public bool IsValid => Errors.Count == 0 && Logs.Count > 0;
}

// Uçuş kaydı dosyasını (CSV) günlük satırlarına çevirir. Dosya önce bütünüyle doğrulanır;
// tek bir satır hatalıysa hiçbir şey kaydedilmez ve hatalar satır numarasıyla gösterilir.
// Değerler yalnızca dosyada varsa doldurulur: boş hücre "ölçüm yok" demektir.
//
// Başlık satırı zorunludur. Tanınan sütunlar (Türkçe veya İngilizce, büyük/küçük harf fark etmez):
//   zaman | time | timestamp            (zorunlu; ISO 8601 ya da gg.aa.yyyy SS:dd[:ss], Z yoksa yerel saat)
//   olay | event | type                 (Bilgi/Uyarı/Hata/Durum Değişikliği/Sistem Olayı; boşsa Bilgi)
//   mesaj | message | description
//   irtifa | altitude | altitude_m      (metre)
//   hiz | hız | speed | speed_mps       (m/s)
//   batarya | battery | battery_percent (%)
//   enlem | lat | latitude
//   boylam | lon | lng | longitude
public sealed class FlightLogImport
{
    public const int MaximumRows = 20_000;

    private static readonly string[] TimeFormats =
    {
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.fff",
        "dd.MM.yyyy HH:mm:ss", "dd.MM.yyyy HH:mm"
    };

    public ImportResult Parse(string text, int flightId)
    {
        List<string> errors = new();
        List<FlightLog> logs = new();
        string[] lines = text.Replace("\r\n", "\n").Split('\n').Where(line => line.Trim().Length > 0).ToArray();
        if (lines.Length < 2)
            return new(logs, new[] { "Dosyada başlık satırı ve en az bir veri satırı olmalıdır." }, 0);
        if (lines.Length - 1 > MaximumRows)
            return new(logs, new[] { $"En fazla {MaximumRows} satır aktarılabilir." }, lines.Length - 1);

        char separator = lines[0].Count(c => c == ';') >= lines[0].Count(c => c == ',') ? ';' : ',';
        string[] header = Split(lines[0], separator).Select(Normalize).ToArray();
        int Column(params string[] names) => Array.FindIndex(header, h => names.Contains(h));
        int time = Column("zaman", "time", "timestamp", "datetime");
        int kind = Column("olay", "event", "type", "eventtype");
        int message = Column("mesaj", "message", "description", "aciklama");
        int altitude = Column("irtifa", "altitude", "altitude_m", "alt");
        int speed = Column("hiz", "speed", "speed_mps");
        int battery = Column("batarya", "battery", "battery_percent");
        int lat = Column("enlem", "lat", "latitude");
        int lon = Column("boylam", "lon", "lng", "longitude");
        if (time < 0)
            return new(logs, new[] { "Başlıkta zaman sütunu bulunamadı (zaman / time / timestamp)." }, lines.Length - 1);
        if ((lat < 0) != (lon < 0))
            errors.Add("Konum için enlem ve boylam sütunlarının ikisi de bulunmalıdır.");

        for (int i = 1; i < lines.Length; i++)
        {
            int row = i + 1;
            string[] cells = Split(lines[i], separator);
            string Cell(int index) => index >= 0 && index < cells.Length ? cells[index].Trim() : "";
            try
            {
                FlightLog log = new()
                {
                    FlightId = flightId,
                    RecordedAt = ParseTime(Cell(time), row),
                    EventType = ParseEvent(Cell(kind), row),
                    Message = Cell(message).Length > 0 ? Cell(message) : "Uçuş kaydından aktarıldı",
                    AltitudeMeters = Number(Cell(altitude), "irtifa", row),
                    SpeedMps = Number(Cell(speed), "hız", row),
                    BatteryPercent = Number(Cell(battery), "batarya", row),
                    Latitude = Number(Cell(lat), "enlem", row),
                    Longitude = Number(Cell(lon), "boylam", row),
                    Source = "Imported"
                };
                log.Validate();
                logs.Add(log);
            }
            catch (DomainException exception)
            {
                errors.Add($"Satır {row}: {exception.Message}");
            }
            if (errors.Count >= 25)
            {
                errors.Add("Hata sayısı çok fazla; ilk 25 hata gösteriliyor.");
                break;
            }
        }
        return new(logs, errors, lines.Length - 1);
    }

    private static DateTime ParseTime(string value, int row)
    {
        if (value.Length == 0)
            throw new InputValidationException("zaman boş.");
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeLocal, out DateTime iso) &&
            (value.EndsWith("Z", StringComparison.OrdinalIgnoreCase) || value.Contains('+')))
            return DateTime.SpecifyKind(iso, DateTimeKind.Utc);
        if (DateTime.TryParseExact(value, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime local))
            return local.ToUniversalTime();
        throw new InputValidationException($"zaman okunamadı: \"{value}\".");
    }

    private static string ParseEvent(string value, int row)
    {
        if (value.Length == 0)
            return "Information";
        string key = Normalize(value);
        foreach ((string code, string text) in DisplayText.EventTypes)
        {
            if (Normalize(code) == key || Normalize(text) == key)
                return code;
        }
        throw new InputValidationException($"olay türü tanınmadı: \"{value}\".");
    }

    private static double? Number(string value, string name, int row)
    {
        if (value.Length == 0)
            return null;
        if (double.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && double.IsFinite(number))
            return number;
        throw new InputValidationException($"{name} sayı değil: \"{value}\".");
    }

    private static string Normalize(string value) =>
        value.Trim().Trim('"').Replace('İ', 'i').Replace('I', 'i').ToLowerInvariant().Replace("\u0307", "")
            .Replace('ı', 'i').Replace('ş', 's').Replace('ğ', 'g').Replace('ü', 'u').Replace('ö', 'o').Replace('ç', 'c')
            .Replace(" ", "").Replace("(", "").Replace(")", "");

    // Tırnak içindeki ayırıcıları koruyan basit CSV bölücü.
    private static string[] Split(string line, char separator)
    {
        List<string> cells = new();
        System.Text.StringBuilder cell = new();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = !quoted;
            }
            else if (c == separator && !quoted) { cells.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(c);
        }
        cells.Add(cell.ToString());
        return cells.ToArray();
    }
}
