using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Models;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages;

// Pilot yönetimi: pilotlar Kullanıcılar tablosundaki operatör ve yöneticilerdir (ayrı tablo yok,
// veri tekrarlanmaz). Uçuş sayısı, süre ve görevler kayıtlardan hesaplanır. Hesap/rol değişikliği
// Kullanıcı Yönetimi'nden yapılır.
public sealed class PilotsPage : XtraUserControl, ICommandPage, IThemeAware
{
    private readonly GridControl grid;
    private readonly GridView view;
    private readonly HtmlView detail = new();
    private readonly List<PageCommand> commands = new();
    private DataSnapshot? data;
    private List<PilotRow> rows = new();

    public PilotsPage()
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(16, 10, 16, 12);
        (grid, view) = UiKit.CreateGrid(Columns.Pilots);
        view.FocusedRowChanged += (sender, e) => ShowDetail(view.GetRow(e.FocusedRowHandle) as PilotRow);

        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        layout.Controls.Add(new CardPanel("Pilotlar", grid, padding: 8) { Note = "Operatör ve yönetici hesapları · istatistikler uçuş kayıtlarından", Margin = new Padding(0, 0, 10, 0) }, 0, 0);
        layout.Controls.Add(new CardPanel("Pilot Ayrıntısı", detail) { Margin = Padding.Empty }, 1, 0);
        Controls.Add(layout);

        commands.Add(new PageCommand("Veri", "Yenile", AppIcons.Refresh, Reload) { Hint = "Pilot istatistiklerini yeniden hesaplar." });
        Load += (sender, e) => Reload();
        UiKit.DataChanged += OnDataChanged;
        ApplyTheme(UiTheme.IsDark);
    }

    public IReadOnlyList<PageCommand> Commands => commands;
    public event EventHandler? CommandStateChanged;

    private void OnDataChanged()
    {
        if (!IsDisposed && Visible)
            Reload();
    }

    private async void Reload()
    {
        try
        {
            (DataSnapshot snapshot, List<CrewMember> pilots) = await Task.Run(() => (new SnapshotService().Load(), new CrewService().Pilots(includeInactive: true)));
            if (IsDisposed)
                return;
            data = snapshot;
            rows = CrewService.Statistics(pilots, snapshot);
            grid.DataSource = rows;
            view.BestFitColumns();
            ShowDetail(view.GetFocusedRow() as PilotRow ?? rows.FirstOrDefault());
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            UiKit.ShowError(exception);
        }
    }

    private void ShowDetail(PilotRow? pilot) => detail.Show(() =>
    {
        if (pilot == null || data == null)
            return "<div class='page'><div class='muted'>Kayıtlı pilot yok. Kullanıcı Yönetimi'nden operatör hesabı açın.</div></div>";
        List<Flight> flights = data.Flights.Where(f => f.PilotId == pilot.Id).OrderByDescending(f => f.TakeoffTime).ToList();
        List<Mission> missions = data.Missions.Where(m => m.PilotId == pilot.Id && m.IsOpen).OrderBy(m => m.PlannedStartDate).ToList();
        var byDrone = flights.Where(f => f.LandingTime.HasValue).GroupBy(f => f.Drone?.DisplayName ?? "İHA")
            .Select(g => (Drone: g.Key, Minutes: g.Sum(f => f.DurationMinutes))).OrderByDescending(x => x.Minutes).Take(5);
        string html = $"<div class='page'><div class='title'>{Html.Text(pilot.FullName)}</div>" +
                      $"<div class='muted'>{Html.Text(pilot.Username)} · {Html.Text(pilot.Role)}</div>" +
                      Html.Badge(pilot.State, StatusStyle.KindOf(pilot.State)) +
                      Html.Field("Toplam uçuş", $"{pilot.Flights}") +
                      Html.Field("Uçuş süresi", DisplayText.Duration(pilot.Hours * 60)) +
                      Html.Field("Açık görev", $"{pilot.OpenMissions}") +
                      Html.Field("Son uçuş", pilot.LastFlight?.ToString("dd.MM.yyyy HH:mm") ?? "Yok");
        if (byDrone.Any())
            html += "<div class='muted' style='margin-top: 10px;'>En çok uçtuğu İHA'lar</div>" +
                    string.Concat(byDrone.Select(x => Html.Field(x.Drone, DisplayText.ShortDuration(x.Minutes))));
        if (missions.Count > 0)
            html += "<div class='muted' style='margin-top: 10px;'>Atandığı açık görevler</div>" +
                    string.Concat(missions.Take(5).Select(m => Html.Field(m.Name, $"{m.PlannedStartDate:dd.MM HH:mm} · {DisplayText.Translate(DisplayText.MissionStatuses, m.Status)}")));
        if (flights.Count > 0)
            html += "<div class='muted' style='margin-top: 10px;'>Son uçuşlar</div>" +
                    string.Concat(flights.Take(5).Select(f => Html.Field(f.FlightNumber,
                        $"{f.TakeoffTime.ToLocalTime():dd.MM HH:mm} · {(f.LandingTime.HasValue ? DisplayText.ShortDuration(f.DurationMinutes) : "havada")}")));
        return html + "</div>";
    });

    public void ApplyTheme(bool dark)
    {
        BackColor = UiTheme.Workspace;
        ShowDetail(view.GetFocusedRow() as PilotRow);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            UiKit.DataChanged -= OnDataChanged;
        base.Dispose(disposing);
    }
}
