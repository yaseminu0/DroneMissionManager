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

// İHA galerisinin kartı: durum, kayıtlı batarya ve sorunsuz günlük oranı halkaları.
internal static class DroneCards
{
    private const string Body = """
        <div class='cell'><div class='drone' id='card'>
          <div class='row between'>
            <div class='head'><div class='title name'>${Model}</div><div class='muted name'>${SerialNumber}</div></div>
            <img src='drone' width='64' height='36'>
          </div>
          <div class='row' style='margin-top: 6px;'><div class='badge' id='status'>${StatusText}</div></div>
          <div class='rings'><img src='${BatteryRing}' class='ring'><img src='${HealthRing}' class='ring'></div>
          <div class='foot'>
            <div class='kv'><div class='muted'>Uçuş</div><div class='val'>${FlightCount}</div></div>
            <div class='kv'><div class='muted'>Toplam</div><div class='val'>${HoursText}</div></div>
            <div class='kv'><div class='muted'>Son uçuş</div><div class='val'>${LastFlightText}</div></div>
          </div>
        </div></div>
        """;

    private const string Styles = """
        .cell { width: 100%; height: 100%; display: flex; flex-direction: row; }
        .drone { flex-grow: 1; margin: 1px 3px 3px 1px; padding: 12px 14px; display: flex; flex-direction: column; background-color: %raised%; border: 1px solid %border%; border-radius: 14px; font-size: 13px; color: %text%; }
        .drone:hover { border: 1px solid %info%; }
        .normal { background-color: %raised%; }
        .selected { border: 1px solid %info%; background-color: %selected%; }
        .head { display: flex; flex-direction: column; flex-grow: 1; overflow: hidden; }
        .name { text-overflow: ellipsis; overflow: hidden; white-space: nowrap; }
        .rings { display: flex; flex-direction: row; justify-content: space-around; margin-top: 8px; }
        .ring { width: 92px; height: 92px; }
        .foot { display: flex; flex-direction: row; justify-content: space-between; margin-top: 8px; padding-top: 8px; border-top: 1px solid %border%; }
        .kv { display: flex; flex-direction: column; }
        .val { font-weight: bold; margin-top: 2px; }
        """;

    public static TileView CreateGallery(GridControl grid)
    {
        TileView view = CardViews.Create(grid, nameof(DroneRow.Model), nameof(DroneRow.SerialNumber),
            nameof(DroneRow.Battery), nameof(DroneRow.Status), nameof(DroneRow.FlightCount), nameof(DroneRow.LastFlightText));
        CardViews.AddComputed<DroneRow>(view, "StatusText",
            row => $"{StatusStyle.SymbolOf(StatusStyle.KindOf(row.Status))} {row.Status}");
        CardViews.AddComputed<DroneRow>(view, "HoursText", row => $"{row.FlightHours:0.#} sa");
        AddRing(view, "BatteryRing", row => RingImage.Get(row.Battery,
            StatusStyle.ColorOf(StatusStyle.BatteryKind(row.Battery)), "Batarya", UiKit.Scale(92)));
        AddRing(view, "HealthRing", row => RingImage.Get(row.CleanLogPercent, UiTheme.Cyan, "Sorunsuz", UiKit.Scale(92)));
        CardViews.OnItem<DroneRow>(view, (card, row) =>
            card.FindElementById("status").ClassName = $"badge {StatusStyle.KindOf(row.Status)}");

        SvgImageCollection images = new();
        images.Add("drone", AppIcons.Get(AppIcons.DroneImage));
        view.HtmlImages = images;
        view.OptionsTiles.Orientation = Orientation.Horizontal;    // tek sıra, yatay kaydırma
        view.OptionsTiles.RowCount = 1;
        view.OptionsTiles.ItemSize = UiKit.Scale(278, 236);
        view.OptionsTiles.HorizontalContentAlignment = HorzAlignment.Near;
        view.OptionsTiles.VerticalContentAlignment = VertAlignment.Top;
        ApplyTheme(view);
        return view;
    }

    private static void AddRing(TileView view, string name, Func<DroneRow, Image> image)
    {
        var column = view.Columns.AddField(name);
        column.UnboundDataType = typeof(Image);
        column.Visible = true;
        view.CustomUnboundColumnData += (sender, e) =>
        {
            if (e.IsGetData && e.Column == column && e.Row is DroneRow row)
                e.Value = image(row);
        };
    }

    public static void ApplyTheme(TileView view)
    {
        CardViews.SetTemplate(view, Body, Styles);
        view.RefreshData();      // halkalar yeni tema renkleriyle yeniden çizilir
    }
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

// Uçuş kayıtlarının yatay zaman şeridi: her uçuş bir kart, kartın altında süresi.
internal static class FlightTrack
{
    private const string Body = """
        <div class='cell'><div class='flight' id='card'>
          <div class='row between'><div class='title' style='font-size: 14px;'>${TimeRange}</div><div class='muted'>${Number}</div></div>
          <div class='name' style='margin-top: 4px;'>${Drone}</div>
          <div class='muted name'>${Mission}</div>
          <div class='rail'><div class='dot' id='a'></div><div class='line' id='line'></div><div class='dot' id='b'></div></div>
          <div class='row between'><div class='badge' id='state'>${DurationText}</div><div class='muted'>${DayText}</div></div>
        </div></div>
        """;

    private const string Styles = """
        .cell { width: 100%; height: 100%; display: flex; flex-direction: row; }
        .flight { flex-grow: 1; margin: 1px 3px 3px 1px; padding: 10px 12px; display: flex; flex-direction: column; background-color: %raised%; border: 1px solid %border%; border-radius: 12px; font-size: 13px; color: %text%; }
        .flight:hover { border: 1px solid %info%; }
        .normal { background-color: %raised%; }
        .selected { border: 1px solid %info%; background-color: %selected%; }
        .name { text-overflow: ellipsis; overflow: hidden; white-space: nowrap; }
        .rail { display: flex; flex-direction: row; align-items: center; margin: 8px 0px; }
        .dot { width: 10px; height: 10px; min-width: 10px; border-radius: 5px; }
        .line { height: 4px; flex-grow: 1; border-radius: 2px; margin: 0px 4px; }
        """;

    public static TileView Create(GridControl grid)
    {
        TileView view = CardViews.Create(grid, nameof(FlightRow.Id), nameof(FlightRow.Drone), nameof(FlightRow.Mission),
            nameof(FlightRow.Takeoff), nameof(FlightRow.Landing), nameof(FlightRow.Minutes));
        CardViews.AddComputed<FlightRow>(view, "TimeRange",
            row => $"{row.Takeoff:HH:mm} - {(row.Landing is DateTime end ? end.ToString("HH:mm") : "sürüyor")}");
        CardViews.AddComputed<FlightRow>(view, "DurationText",
            row => row.Landing == null ? "● İniş bekliyor" : Common.DisplayText.ShortDuration(row.Minutes));
        CardViews.AddComputed<FlightRow>(view, "DayText", row => $"{row.Takeoff:dd.MM.yyyy}");
        CardViews.AddComputed<FlightRow>(view, "Number", row => $"Uçuş {row.Id}");
        CardViews.OnItem<FlightRow>(view, (card, row) =>
        {
            StatusKind kind = row.Landing == null ? StatusKind.Info : StatusKind.Good;
            card.FindElementById("state").ClassName = $"badge {kind}";
            card.FindElementById("line").ClassName = $"line bar{kind}";
            card.FindElementById("a").ClassName = $"dot bar{kind}";
            card.FindElementById("b").ClassName = row.Landing == null ? "dot barNeutral" : $"dot bar{kind}";
        });
        view.OptionsTiles.Orientation = Orientation.Horizontal;
        view.OptionsTiles.RowCount = 1;
        view.OptionsTiles.ItemSize = UiKit.Scale(210, 142);
        view.SortInfo.Add(view.Columns[nameof(FlightRow.Takeoff)], DevExpress.Data.ColumnSortOrder.Descending);
        ApplyTheme(view);
        return view;
    }

    public static void ApplyTheme(TileView view) => CardViews.SetTemplate(view, Body, Styles);
}
