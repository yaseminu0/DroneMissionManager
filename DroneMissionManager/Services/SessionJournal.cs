namespace DroneMissionManager.Services;

public sealed record JournalEntry(DateTime Time, string Type, string Message);

// Uygulama açık kaldığı sürece yapılan işlemler ve oluşan hatalar. Veritabanına yazılmaz.
public static class SessionJournal
{
    private const int Limit = 500;
    private static readonly List<JournalEntry> Items = new();

    public static DateTime StartedAt { get; } = DateTime.Now;
    public static IReadOnlyList<JournalEntry> Entries => Items;
    public static event EventHandler? Changed;

    public static void Info(string message) => Add("Bilgi", message);
    public static void Error(string message) => Add("Hata", message);

    private static void Add(string type, string message)
    {
        Items.Insert(0, new JournalEntry(DateTime.Now, type, message));
        if (Items.Count > Limit)
            Items.RemoveAt(Limit);
        Changed?.Invoke(null, EventArgs.Empty);
    }
}
