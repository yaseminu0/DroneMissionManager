namespace DroneMissionManager.Common;

// Veritabanındaki değerler değiştirilmez; yalnızca ekranda Türkçeleri gösterilir.
public static class DisplayText
{
    public static readonly IReadOnlyDictionary<string, string> DroneStatuses = new Dictionary<string, string>
    {
        ["Available"] = "Müsait",
        ["In Mission"] = "Görevde",
        ["Maintenance Planned"] = "Bakım Planlandı",
        ["Maintenance"] = "Bakımda",
        ["Maintenance Test"] = "Test Aşamasında",
        ["Maintenance Completed"] = "Bakımı Tamamlandı"
    };

    public static readonly IReadOnlyDictionary<string, string> Roles = new Dictionary<string, string>
    {
        ["Admin"] = "Yönetici",
        ["Operator"] = "Operatör",
        ["Technician"] = "Teknisyen"
    };

    public static readonly IReadOnlyDictionary<string, string> MissionStatuses = new Dictionary<string, string>
    {
        ["Planned"] = "Planlandı (Beklemede)",
        ["Approved"] = "Onaylandı",
        ["In Progress"] = "Devam Ediyor",
        ["Completed"] = "Tamamlandı",
        ["Cancelled"] = "İptal Edildi"
    };

    public static readonly IReadOnlyDictionary<string, string> EventTypes = new Dictionary<string, string>
    {
        ["Information"] = "Bilgi",
        ["Warning"] = "Uyarı",
        ["Error"] = "Hata",
        ["Status Change"] = "Durum Değişikliği",
        ["System Event"] = "Sistem Olayı"
    };

    public static readonly IReadOnlyDictionary<string, string> MissionTypes = new Dictionary<string, string>
    {
        [""] = "Belirtilmedi",
        ["Inspection"] = "Denetim / Keşif",
        ["Mapping"] = "Haritalama",
        ["Surveillance"] = "Gözetleme",
        ["SearchRescue"] = "Arama Kurtarma",
        ["Delivery"] = "Taşıma",
        ["Training"] = "Eğitim",
        ["Test"] = "Test Uçuşu"
    };

    public static readonly IReadOnlyDictionary<string, string> MaintenanceTypes = new Dictionary<string, string>
    {
        ["Scheduled"] = "Periyodik Bakım",
        ["Repair"] = "Arıza Onarımı",
        ["Inspection"] = "Muayene",
        ["Battery"] = "Batarya Bakımı",
        ["Firmware"] = "Yazılım Güncelleme",
        ["Calibration"] = "Kalibrasyon"
    };

    public static readonly IReadOnlyDictionary<string, string> MaintenanceStatuses = new Dictionary<string, string>
    {
        ["Open"] = "Açık",
        ["In Progress"] = "Çalışılıyor",
        ["Testing"] = "Test Ediliyor",
        ["Completed"] = "Tamamlandı"
    };

    public static readonly IReadOnlyDictionary<string, string> LogSources = new Dictionary<string, string>
    {
        ["Manual"] = "Elle girildi",
        ["Imported"] = "Dosyadan aktarıldı"
    };

    // Sözlükte olmayan eski değerler olduğu gibi gösterilir.
    public static string Translate(IReadOnlyDictionary<string, string> map, string value) =>
        map.TryGetValue(value, out string? text) ? text : value;

    public static string Duration(double minutes)
    {
        TimeSpan span = TimeSpan.FromMinutes(Math.Round(minutes));
        return $"{(int)span.TotalHours} saat {span.Minutes} dakika";
    }

    // Tablo ve kartlar için kısa biçim: "57 dk", "1 sa 52 dk".
    public static string ShortDuration(double minutes)
    {
        TimeSpan span = TimeSpan.FromMinutes(Math.Round(minutes));
        if (span.TotalHours < 1)
            return $"{span.Minutes} dk";
        return span.Minutes == 0 ? $"{(int)span.TotalHours} sa" : $"{(int)span.TotalHours} sa {span.Minutes} dk";
    }
}
