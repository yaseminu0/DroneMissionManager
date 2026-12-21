using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using DroneMissionManager.Common;

namespace DroneMissionManager.Forms;

public enum StatusKind { Neutral, Info, Good, Warning, Critical }

// Bir durumun rengi ve simgesi her ekranda aynıdır. Durum yalnızca renkle değil,
// simge ve metinle de anlatılır.
internal static class StatusStyle
{
    private static readonly Dictionary<string, StatusKind> Kinds = new()
    {
        [DisplayText.DroneStatuses["Available"]] = StatusKind.Good,
        [DisplayText.DroneStatuses["In Mission"]] = StatusKind.Info,
        [DisplayText.DroneStatuses["Maintenance"]] = StatusKind.Warning,
        [DisplayText.MissionStatuses["Planned"]] = StatusKind.Neutral,
        [DisplayText.MissionStatuses["In Progress"]] = StatusKind.Info,
        [DisplayText.MissionStatuses["Completed"]] = StatusKind.Good,
        [DisplayText.MissionStatuses["Cancelled"]] = StatusKind.Critical,
        ["Çalışıyor"] = StatusKind.Good,
        ["Sorun var"] = StatusKind.Critical,
        [DisplayText.EventTypes["Information"]] = StatusKind.Info,
        [DisplayText.EventTypes["Warning"]] = StatusKind.Warning,
        [DisplayText.EventTypes["Error"]] = StatusKind.Critical,
        [DisplayText.EventTypes["Status Change"]] = StatusKind.Good,
        [DisplayText.EventTypes["System Event"]] = StatusKind.Neutral
    };

    public static StatusKind KindOf(string text) => Kinds.GetValueOrDefault(text, StatusKind.Neutral);

    public static StatusKind BatteryKind(double level) =>
        level <= 20 ? StatusKind.Critical : level <= 45 ? StatusKind.Warning : StatusKind.Good;

    public static Color ColorOf(StatusKind kind) => kind switch
    {
        StatusKind.Good => UiTheme.Green600,
        StatusKind.Info => UiTheme.Blue600,
        StatusKind.Warning => UiTheme.Amber600,
        StatusKind.Critical => UiTheme.Red600,
        _ => UiTheme.TextSecondaryDark
    };

    public static Color SoftColorOf(StatusKind kind) => kind switch
    {
        StatusKind.Good => UiTheme.Green100,
        StatusKind.Info => UiTheme.Blue100,
        StatusKind.Warning => UiTheme.Amber100,
        StatusKind.Critical => UiTheme.Red100,
        _ => UiTheme.SurfaceDarkHover
    };

    public static string SymbolOf(StatusKind kind) => kind switch
    {
        StatusKind.Good => "✓",
        StatusKind.Info => "●",
        StatusKind.Warning => "▲",
        StatusKind.Critical => "✕",
        _ => "○"
    };

    // Tablodaki durum hücresini renkli etiket olarak çizer.
    public static void DrawCell(object? sender, RowCellCustomDrawEventArgs e)
    {
        if (e.RowHandle < 0 || string.IsNullOrEmpty(e.DisplayText))
            return;

        StatusKind kind = KindOf(e.DisplayText);
        Font font = AppFonts.Body(9F, FontStyle.Bold);
        const int symbolWidth = 18;

        e.Appearance.DrawBackground(e.Cache, e.Bounds);
        int height = UiKit.Scale(20);
        int width = Math.Min(e.Bounds.Width - 8, (int)e.Cache.CalcTextSize(e.DisplayText, font).Width + symbolWidth + 22);
        Rectangle pill = new(e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - height) / 2, width, height);
        using (var path = Drawing.RoundedRectangle(pill, height / 2))
        using (SolidBrush brush = new(SoftColorOf(kind)))
        {
            e.Cache.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Cache.FillPath(brush, path);
        }

        using StringFormat format = new()
        {
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };
        Brush text = e.Cache.GetSolidBrush(ColorOf(kind));
        e.Cache.DrawString(SymbolOf(kind), AppFonts.Installed(8F, FontStyle.Bold), text,
            new Rectangle(pill.X + 8, pill.Y, symbolWidth, pill.Height), format);
        e.Cache.DrawString(e.DisplayText, font, text,
            new Rectangle(pill.X + 8 + symbolWidth, pill.Y, pill.Width - symbolWidth - 12, pill.Height), format);
        e.Handled = true;
    }
}

internal static class Drawing
{
    public static System.Drawing.Drawing2D.GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
    {
        int size = Math.Max(1, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        System.Drawing.Drawing2D.GraphicsPath path = new();
        path.AddArc(bounds.X, bounds.Y, size, size, 180, 90);
        path.AddArc(bounds.Right - size, bounds.Y, size, size, 270, 90);
        path.AddArc(bounds.Right - size, bounds.Bottom - size, size, size, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - size, size, size, 90, 90);
        path.CloseFigure();
        return path;
    }
}
