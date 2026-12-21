using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Tile;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms;

// TileView (kart görünümü) kurulumunun ortak adımları.
internal static class CardViews
{
    private const string Selected = " selected";
    private const string Normal = " normal";   // seçim kalkınca biçim açıkça geri verilir

    public static TileView Create(GridControl grid, params string[] fields)
    {
        TileView view = new(grid);
        grid.ViewCollection.Add(view);
        foreach (string field in fields)
            view.Columns.AddField(field).Visible = true;
        view.OptionsTiles.ItemPadding = new Padding(0);
        view.OptionsTiles.IndentBetweenItems = 12;
        view.OptionsTiles.Padding = new Padding(4);
        view.OptionsTiles.HighlightFocusedTileStyle = HighlightFocusedTileStyle.None;
        view.OptionsTiles.Orientation = Orientation.Vertical;
        view.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        return view;
    }

    // Kartta gösterilen fakat kayıtta bulunmayan hesaplanmış alan.
    public static void AddComputed<TRow>(TileView view, string name, Func<TRow, string> value)
        where TRow : class
    {
        var column = view.Columns.AddField(name);
        column.UnboundDataType = typeof(string);
        column.Visible = true;
        view.CustomUnboundColumnData += (sender, e) =>
        {
            if (e.IsGetData && e.Column == column && e.Row is TRow row)
                e.Value = value(row);
        };
    }

    // Karta göre değişen biçim (durum rengi, batarya çubuğu, seçim) burada verilir.
    // Şablonda kartın kendisi "card" kimliğini taşımalıdır.
    public static void OnItem<TRow>(TileView view, Action<DxHtmlElement, TRow> apply) where TRow : class, IRow
    {
        view.ItemCustomize += (sender, e) =>
        {
            if (e.HtmlElement == null || view.GetRow(e.RowHandle) is not TRow row)
                return;
            DxHtmlElement card = e.HtmlElement.FindElementById("card");
            card.ClassName = card.ClassName.Replace(Selected, "").Replace(Normal, "") +
                             (Equals(view.Tag, row.Id) ? Selected : Normal);
            apply(e.HtmlElement, row);
        };
    }

    // Klavye odağı değil, sayfada seçili olan kayıt vurgulanır.
    public static void ShowSelected(TileView view, int? id)
    {
        object? previous = view.Tag;
        view.Tag = id;
        // TileView hazır kartları saklar; yalnızca eski ve yeni seçili kart yeniden çizilir.
        for (int handle = 0; handle < view.DataRowCount; handle++)
        {
            if (view.GetRow(handle) is IRow row && (Equals(previous, row.Id) || row.Id == id))
                view.RefreshRow(handle);
        }
    }

    public static void SetBattery(DxHtmlElement card, double level) =>
        card.FindElementById("battery").SetInnerHtml(
            $"<div class='bar bar{StatusStyle.BatteryKind(level)}' style='width: {(int)level}%;'></div>");

    public static void SetTemplate(TileView view, string body, string styles)
    {
        var template = Html.Template(body, styles);
        view.TileHtmlTemplate.Template = template.Template;
        view.TileHtmlTemplate.Styles = template.Styles;
        view.Appearance.EmptySpace.BackColor = UiTheme.SurfaceDark;
        view.Appearance.EmptySpace.Options.UseBackColor = true;
        foreach (AppearanceObject appearance in new[]
                 { view.Appearance.ItemNormal, view.Appearance.ItemFocused, view.Appearance.ItemHovered })
        {
            appearance.BackColor = appearance.BorderColor = Color.Transparent;
            appearance.Font = AppFonts.Installed(9.75F);
            appearance.Options.UseBackColor = appearance.Options.UseBorderColor = appearance.Options.UseFont = true;
        }
    }
}

// İHA galerisinin kartı.
internal static class DroneCards
{
    private const string Body = """
        <div class='cell'><div class='drone' id='card'>
          <div class='photo'><img src='drone' width='190' height='104'></div>
          <div class='info'>
            <div class='title name'>${Model}</div>
            <div class='muted'>${SerialNumber}</div>
            <div class='row between' style='margin-top: 10px;'>
              <div class='badge' id='status'>${StatusText}</div>
              <div>${BatteryText}</div>
            </div>
            <div class='track' id='battery' style='margin-top: 10px;'></div>
          </div>
        </div></div>
        """;

    private const string Styles = """
        .cell { width: 100%; height: 100%; display: flex; flex-direction: row; }
        .drone { flex-grow: 1; margin: 1px 3px 3px 1px; display: flex; flex-direction: column; background-color: %raised%; border: 1px solid %border%; border-radius: 12px; font-size: 13px; color: %text%; }
        .drone:hover { border: 1px solid %info%; }
        .normal { background-color: %raised%; }
        .selected { border: 1px solid %info%; background-color: %selected%; }
        .photo { height: 116px; display: flex; justify-content: center; align-items: center; background-color: %hover%; border-radius: 11px 11px 0px 0px; }
        .info { padding: 12px 14px; display: flex; flex-direction: column; }
        .name { text-overflow: ellipsis; overflow: hidden; white-space: nowrap; }
        """;

    public static TileView CreateGallery(GridControl grid)
    {
        TileView view = CardViews.Create(grid, nameof(DroneRow.Model), nameof(DroneRow.SerialNumber),
            nameof(DroneRow.Battery), nameof(DroneRow.Status));
        AddStatusFields(view);
        view.OptionsTiles.ItemSize = UiKit.Scale(236, 232);
        view.OptionsTiles.HorizontalContentAlignment = HorzAlignment.Near;
        view.OptionsFind.AlwaysVisible = true;
        view.OptionsFind.FindNullPrompt = "İHA ara...";
        ApplyTheme(view);
        return view;
    }

    private static void AddStatusFields(TileView view)
    {
        CardViews.AddComputed<DroneRow>(view, "StatusText",
            row => $"{StatusStyle.SymbolOf(StatusStyle.KindOf(row.Status))} {row.Status}");
        CardViews.AddComputed<DroneRow>(view, "BatteryText", row => $"Batarya %{row.Battery:0}");
        CardViews.OnItem<DroneRow>(view, (card, row) =>
        {
            card.FindElementById("status").ClassName = $"badge {StatusStyle.KindOf(row.Status)}";
            CardViews.SetBattery(card, row.Battery);
        });

        SvgImageCollection images = new();
        images.Add("drone", AppIcons.Get(AppIcons.DroneImage));
        view.HtmlImages = images;
    }

    public static void ApplyTheme(TileView view) => CardViews.SetTemplate(view, Body, Styles);
}

// Uçuş günlüklerinin zaman çizelgesi.
internal static class LogCards
{
    private const string Body = """
        <div class='event'>
          <div class='time'><div class='title'>${Clock}</div><div class='muted'>${Day}</div></div>
          <div class='rail'><div class='dot' id='dot'></div><div class='line'></div></div>
          <div class='box' id='card'>
            <div class='row between'><div class='message'>${Message}</div><div class='badge' id='type'>${TypeText}</div></div>
            <div class='muted' style='margin-top: 2px;'>${Source}</div>
          </div>
        </div>
        """;

    private const string Styles = """
        .event { width: 100%; height: 100%; display: flex; flex-direction: row; font-size: 13px; color: %text%; }
        .time { width: 84px; min-width: 84px; text-align: right; padding: 12px 10px 0px 0px; display: flex; flex-direction: column; }
        .rail { width: 26px; min-width: 26px; display: flex; flex-direction: column; align-items: center; }
        .dot { width: 12px; height: 12px; min-height: 12px; border-radius: 6px; margin-top: 16px; }
        .line { width: 2px; flex-grow: 1; background-color: %border%; margin-top: 4px; }
        .box { flex-grow: 1; margin: 5px 8px; padding: 9px 14px; background-color: %raised%; border: 1px solid %border%; border-radius: 10px; display: flex; flex-direction: column; }
        .event:hover .box { border: 1px solid %info%; }
        .normal { background-color: %raised%; }
        .selected { border: 1px solid %info%; background-color: %selected%; }
        .message { font-weight: bold; text-overflow: ellipsis; overflow: hidden; white-space: nowrap; }
        """;

    public static TileView CreateTimeline(GridControl grid)
    {
        TileView view = CardViews.Create(grid, nameof(LogRow.Message), nameof(LogRow.EventType),
            nameof(LogRow.RecordedAt), nameof(LogRow.Drone));
        CardViews.AddComputed<LogRow>(view, "Clock", row => $"{row.RecordedAt:HH:mm}");
        CardViews.AddComputed<LogRow>(view, "Day", row => $"{row.RecordedAt:dd.MM.yyyy}");
        CardViews.AddComputed<LogRow>(view, "TypeText",
            row => $"{StatusStyle.SymbolOf(StatusStyle.KindOf(row.EventType))} {row.EventType}");
        CardViews.OnItem<LogRow>(view, (card, row) =>
        {
            StatusKind kind = StatusStyle.KindOf(row.EventType);
            card.FindElementById("type").ClassName = $"badge {kind}";
            card.FindElementById("dot").ClassName = $"dot bar{kind}";
        });
        CardViews.AddComputed<LogRow>(view, "Source", row => $"Uçuş #{row.FlightId} · {row.Drone}");
        view.OptionsTiles.LayoutMode = TileViewLayoutMode.List;
        view.OptionsTiles.ItemSize = UiKit.Scale(300, 64);
        view.OptionsTiles.IndentBetweenItems = 0;
        view.OptionsFind.AlwaysVisible = true;
        view.OptionsFind.FindNullPrompt = "Günlüklerde ara...";
        ApplyTheme(view);
        return view;
    }

    public static void ApplyTheme(TileView view) => CardViews.SetTemplate(view, Body, Styles);
}
