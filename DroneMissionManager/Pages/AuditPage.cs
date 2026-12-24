using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DroneMissionManager.Forms;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages;

// Denetim kaydı (yalnızca yönetici): kim, ne zaman, hangi kayıtta, ne yaptı, sonuç. Kayıtlar
// salt okunurdur; parola, kod ve parola özeti hiçbir zaman yazılmaz.
public sealed class AuditPage : XtraUserControl, ICommandPage, IThemeAware
{
    private static readonly ColumnSpec[] Spec =
    {
        new(nameof(AuditRow.At), "Zaman", true), new(nameof(AuditRow.User), "Kullanıcı"),
        new(nameof(AuditRow.Action), "İşlem"), new(nameof(AuditRow.Entity), "Alan"),
        new(nameof(AuditRow.Record), "Kayıt"), new(nameof(AuditRow.Summary), "Açıklama"),
        new(nameof(AuditRow.Result), "Sonuç")
    };

    private readonly GridControl grid;
    private readonly GridView view;
    private readonly List<PageCommand> commands = new();

    public AuditPage()
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(16, 10, 16, 12);
        (grid, view) = UiKit.CreateGrid(Spec);
        Controls.Add(new CardPanel("Denetim Kaydı", grid, padding: 8) { Note = "Son 1000 işlem · salt okunur · arama kutusu tüm sütunlarda arar" });
        commands.Add(new PageCommand("Veri", "Yenile", AppIcons.Refresh, Reload) { Hint = "Denetim kaydını yeniden okur." });
        commands.Add(new PageCommand("Çıktı", "CSV", AppIcons.Csv, () => UiKit.ExportCsv(grid, "Denetim Kaydı")) { Hint = "Listede görünen kayıtları CSV olarak kaydeder." });
        Load += (sender, e) => Reload();
        BackColor = UiTheme.Workspace;
    }

    public IReadOnlyList<PageCommand> Commands => commands;
    public event EventHandler? CommandStateChanged;

    private async void Reload()
    {
        try
        {
            List<AuditRow> rows = await Task.Run(() => AuditService.Recent().Select(AuditText.Row).ToList());
            if (IsDisposed)
                return;
            grid.DataSource = rows;
            view.BestFitColumns();
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
    }

    public void ApplyTheme(bool dark) => BackColor = UiTheme.Workspace;
}
