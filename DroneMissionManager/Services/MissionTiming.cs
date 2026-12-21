using DroneMissionManager.Models;

namespace DroneMissionManager.Services;

// Görevin zamana bağlı göstergeleri. Veritabanında ayrı bir öncelik veya ilerleme
// alanı yoktur; ikisi de plan tarihlerinden ve durumdan hesaplanır.
public static class MissionTiming
{
    public const string Critical = "Gecikmiş";
    public const string High = "Yüksek";
    public const string Medium = "Orta";
    public const string Low = "Düşük";
    public const string None = "—";

    public static string Priority(Mission mission, DateTime now)
    {
        if (!mission.IsOpen)
            return None;
        if (mission.PlannedEndDate < now)
            return Critical;                     // bitiş geçti, görev hâlâ açık
        if (mission.PlannedStartDate <= now.AddHours(24))
            return High;                         // sürüyor veya 24 saat içinde başlıyor
        return mission.PlannedStartDate <= now.AddDays(7) ? Medium : Low;
    }

    // Planlanan sürenin geçen kısmı (%). İptal edilen görevde hesaplanmaz.
    public static double? ElapsedPercent(Mission mission, DateTime now)
    {
        if (mission.Status == "Cancelled")
            return null;
        if (mission.Status == "Completed" || now >= mission.PlannedEndDate)
            return 100;
        if (now <= mission.PlannedStartDate)
            return 0;
        double total = (mission.PlannedEndDate - mission.PlannedStartDate).TotalMinutes;
        return total <= 0 ? 100 : Math.Round(100 * (now - mission.PlannedStartDate).TotalMinutes / total);
    }
}
