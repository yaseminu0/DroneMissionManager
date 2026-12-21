namespace DroneMissionManager.Forms;

// Bir sayfanın komut çubuğunda (Ribbon) sunduğu tek komut.
public sealed record PageCommand(string Group, string Caption, string Icon, Action Execute)
{
    public string Hint { get; init; } = "";
    public Func<bool> CanExecute { get; init; } = () => true;
}

// Arayüz (interface): ana form sayfanın türünü bilmeden komutlarını gösterir.
public interface ICommandPage
{
    IReadOnlyList<PageCommand> Commands { get; }

    // Seçim değişince "Güncelle" ve "Sil" gibi komutların etkinliği yenilenir.
    event EventHandler? CommandStateChanged;
}
