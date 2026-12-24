namespace DroneMissionManager.Services;

public sealed record JournalEntry(DateTime Time, string Type, string Message);

// Uygulama açık kaldığı sürece yapılan işlemler ve oluşan hatalar (bellekte, en fazla 500 kayıt).
// Hata ve uyarılar ayrıca AppLog ile yerel günlük dosyasına yazılır. Arka plan görevlerinden de
// çağrılabilir; liste kilitle korunur.
public static class SessionJournal
{
    private const int Limit = 500;
    private static readonly object Gate = new();
    private static readonly List<JournalEntry> Items = new();

    public static DateTime StartedAt { get; } = DateTime.Now;

    public static IReadOnlyList<JournalEntry> Entries
    {
        get { lock (Gate) return Items.ToList(); }
    }

    // Abone, olayı arka plan iş parçacığından da alabilir; arayüzü güncellemeden önce Invoke etmelidir.
    public static event EventHandler? Changed;

    public static void Info(string message) => Add("Bilgi", message);
    public static void Warning(string message) { Add("Uyarı", message); AppLog.Write("WARN", message); }
    public static void Error(string message) { Add("Hata", message); AppLog.Write("ERROR", message); }

    private static void Add(string type, string message)
    {
        lock (Gate)
        {
            Items.Insert(0, new JournalEntry(DateTime.Now, type, message));
            if (Items.Count > Limit)
                Items.RemoveAt(Limit);
        }
        Changed?.Invoke(null, EventArgs.Empty);
    }
}
