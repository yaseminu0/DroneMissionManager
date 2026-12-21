using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGauges.Core.Base;
using DevExpress.XtraGauges.Core.Drawing;
using DevExpress.XtraGauges.Core.Model;
using DevExpress.XtraGauges.Win;
using DevExpress.XtraGauges.Win.Gauges.Circular;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Services;

namespace DroneMissionManager.Pages;

// Kontrol paneli ve analiz sekmesinin ortak grafikleri.
internal static class DashboardCharts
{
    public static Control Empty(string message)
    {
        LabelControl label = new() { Text = message, AutoSizeMode = LabelAutoSizeMode.None, Dock = DockStyle.Fill };
        UiTheme.ConfigureLabel(label, 10F, FontStyle.Regular, UiTheme.TextSecondaryDark);
        label.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        label.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        label.Appearance.Options.UseTextOptions = true;
        return label;
    }

    public static Control WeeklyColumns(IReadOnlyList<TrendPoint> points, string unit)
    {
        Series series = new(unit, ViewType.Bar) { ArgumentScaleType = ScaleType.Qualitative };
        foreach (TrendPoint point in points)
            series.Points.Add(new SeriesPoint($"{point.Start:dd MMM}", point.Value));
        ChartControl chart = CreateBarChart(series, points.Max(p => p.Value), horizontal: false);
        series.ToolTipPointPattern = $"{{A}} haftası: {{V:0}} {unit}";
        return chart;
    }

    public static Control HorizontalBars(IReadOnlyList<(string Name, double Value)> items, string pattern)
    {
        if (items.Count == 0)
            return Empty("Gösterilecek kayıt yok");

        Series series = new("Değer", ViewType.Bar);
        foreach (var (name, value) in items)
            series.Points.Add(new SeriesPoint(name, value));
        ChartControl chart = CreateBarChart(series, items.Max(item => item.Value), horizontal: true);
        series.Label.TextPattern = pattern;
        return chart;
    }

    // Kaydı olmayan durumlar da 0 olarak görünür; sıra her zaman aynıdır.
    public static Control MissionBars(Dictionary<string, int> counts) =>
        counts.Count == 0
            ? Empty("Henüz görev kaydı yok")
            : HorizontalBars(DisplayText.MissionStatuses.Values.Union(counts.Keys)
                .Select(name => (name, (double)counts.GetValueOrDefault(name))).ToList(), "{V:0}");

    public static Control DroneDoughnut(Dictionary<string, int> counts)
    {
        if (counts.Count == 0)
            return Empty("Henüz İHA kaydı yok");

        Series series = new("İHA", ViewType.Doughnut);
        foreach (string name in DisplayText.DroneStatuses.Values.Union(counts.Keys))
        {
            if (counts.TryGetValue(name, out int count))
                series.Points.Add(new SeriesPoint(name, count)
                    { Color = StatusStyle.ColorOf(StatusStyle.KindOf(name)) });
        }
        series.LegendTextPattern = "{A}: {V}";

        ChartControl chart = CreateChart(series);
        series.LabelsVisibility = DefaultBoolean.False;   // değerler açıklamada yazar
        DoughnutSeriesView view = (DoughnutSeriesView)series.View;
        view.HoleRadiusPercent = 68;
        view.TotalLabel.Visible = true;
        view.TotalLabel.TextPattern = "{TV}";
        view.TotalLabel.Font = AppFonts.Installed(18F, FontStyle.Bold);
        view.TotalLabel.TextColor = UiTheme.TextPrimaryDark;
        view.TotalLabel.BackColor = Color.Transparent;

        chart.Legend.Visibility = DefaultBoolean.True;
        chart.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.Center;
        chart.Legend.AlignmentVertical = LegendAlignmentVertical.BottomOutside;
        chart.Legend.Direction = LegendDirection.LeftToRight;
        chart.Legend.BackColor = Color.Transparent;
        chart.Legend.Border.Visibility = DefaultBoolean.False;
        chart.Legend.TextColor = UiTheme.TextPrimaryDark;
        chart.Legend.Font = AppFonts.Installed(8.5F);
        return chart;
    }

    // İki dairesel gösterge: kayıtlı batarya ortalaması ve müsait İHA oranı.
    public static Control FleetGauges(DataSnapshot data)
    {
        if (data.Drones.Count == 0)
            return Empty("Henüz İHA kaydı yok");

        double battery = data.Drones.Average(d => d.BatteryLevel);
        double available = 100.0 * data.Drones.Count(d => d.Status == "Available") / data.Drones.Count;

        TableLayoutPanel row = new() { ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        row.Controls.Add(CreateGauge("Ort. batarya", battery,
            StatusStyle.ColorOf(StatusStyle.BatteryKind(battery))), 0, 0);
        row.Controls.Add(CreateGauge("Müsait İHA", available, UiTheme.Blue600), 1, 0);
        return row;
    }

    private static Control CreateGauge(string caption, double percent, Color color)
    {
        GaugeControl control = new()
        {
            Dock = DockStyle.Fill, BackColor = UiTheme.SurfaceDark,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, AutoLayout = true
        };
        CircularGauge gauge = control.AddCircularGauge();

        ArcScaleComponent scale = gauge.AddScale();
        scale.MinValue = 0;
        scale.MaxValue = 100;
        scale.StartAngle = -225;
        scale.EndAngle = 45;
        scale.EnableAnimation = false;
        scale.Value = (float)percent;
        scale.MajorTickmark.ShowTick = scale.MajorTickmark.ShowText = false;
        scale.MinorTickmark.ShowTick = false;

        ArcScaleRangeBarComponent bar = gauge.AddRangeBar();
        bar.ArcScale = scale;
        bar.StartOffset = 84;
        bar.EndOffset = 4;
        bar.RoundedCaps = true;
        bar.ShowBackground = true;
        bar.AppearanceRangeBar.ContentBrush = new SolidBrushObject(color);
        bar.AppearanceRangeBar.BackgroundBrush = new SolidBrushObject(UiTheme.SurfaceDarkHover);

        var label = new DevExpress.XtraGauges.Win.Base.LabelComponent(caption)
        {
            Text = $"%{percent:0}",
            Position = new PointF2D(125, 125),
            Size = new SizeF(160, 60)
        };
        label.AppearanceText.Font = AppFonts.Installed(26F, FontStyle.Bold);
        label.AppearanceText.TextBrush = new SolidBrushObject(UiTheme.TextPrimaryDark);
        gauge.Labels.Add(label);

        LabelControl text = new()
        {
            Text = caption, Dock = DockStyle.Bottom, Height = 22, AutoSizeMode = LabelAutoSizeMode.None
        };
        UiTheme.ConfigureLabel(text, 9F, FontStyle.Regular, UiTheme.TextSecondaryDark);
        text.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        text.Appearance.Options.UseTextOptions = true;

        Panel panel = new() { Dock = DockStyle.Fill, BackColor = UiTheme.SurfaceDark, Margin = Padding.Empty };
        panel.Controls.Add(control);
        panel.Controls.Add(text);
        return panel;
    }

    private static ChartControl CreateBarChart(Series series, double maximum, bool horizontal)
    {
        ChartControl chart = CreateChart(series);
        BarSeriesView view = (BarSeriesView)series.View;
        view.Color = UiTheme.Blue600;
        view.BarWidth = 0.5;
        view.FillStyle.FillMode = FillMode.Solid;
        view.Border.Visibility = DefaultBoolean.False;

        BarSeriesLabel label = (BarSeriesLabel)series.Label;
        label.Position = BarSeriesLabelPosition.Top;
        label.TextPattern = "{V:0}";
        label.BackColor = Color.Transparent;
        label.Border.Visibility = DefaultBoolean.False;
        label.LineVisibility = DefaultBoolean.False;
        label.TextColor = UiTheme.TextPrimaryDark;
        label.Font = AppFonts.Installed(9.5F, FontStyle.Bold);

        XYDiagram diagram = (XYDiagram)chart.Diagram;
        diagram.Rotated = horizontal;
        diagram.DefaultPane.BackColor = Color.Transparent;
        diagram.DefaultPane.BorderVisible = false;
        diagram.AxisX.Reverse = horizontal;
        diagram.AxisX.Tickmarks.Visible = false;
        diagram.AxisX.Tickmarks.MinorVisible = false;
        diagram.AxisX.Color = UiTheme.BorderDark;
        diagram.AxisX.Label.TextColor = UiTheme.TextSecondaryDark;
        diagram.AxisX.Label.Font = AppFonts.Installed(8.5F);
        diagram.AxisX.Label.ResolveOverlappingOptions.AllowHide = !horizontal;
        // Her çubuğun değeri üzerinde yazdığı için sayı ekseni gizlidir.
        diagram.AxisY.Visibility = DefaultBoolean.False;
        diagram.AxisY.GridLines.Visible = false;
        diagram.AxisY.WholeRange.SetMinMaxValues(0, Math.Max(1, maximum) * 1.2);
        diagram.AxisY.WholeRange.SideMarginsValue = 0;
        return chart;
    }

    private static ChartControl CreateChart(Series series)
    {
        ChartControl chart = new() { BackColor = UiTheme.SurfaceDark };
        chart.Series.Add(series);
        chart.BorderOptions.Visibility = DefaultBoolean.False;
        chart.Legend.Visibility = DefaultBoolean.False;
        chart.Padding.All = 2;
        series.LabelsVisibility = DefaultBoolean.True;
        series.ToolTipPointPattern = "{A}: {V} kayıt";
        series.ToolTipEnabled = DefaultBoolean.True;
        series.CrosshairEnabled = DefaultBoolean.False;
        return chart;
    }
}

// Veri okunurken kartların yerini gösteren iskelet; hata olursa mesajı gösterir.
internal sealed class SkeletonPanel : Panel, IThemeAware
{
    private readonly System.Windows.Forms.Timer pulse = new() { Interval = 60 };
    private int step;
    private string title = "";
    private string message = "";

    public SkeletonPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = UiTheme.Workspace;
        pulse.Tick += (sender, e) => { step++; Invalidate(); };
        pulse.Start();
    }

    public void ShowMessage(string heading, string detail)
    {
        title = heading;
        message = detail;
        pulse.Stop();
        Invalidate();
    }

    public void ApplyTheme(bool dark) => BackColor = UiTheme.Workspace;

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
            pulse.Stop();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (title.Length > 0)
        {
            TextRenderer.DrawText(e.Graphics, title, AppFonts.Heading(16F),
                new Rectangle(0, Height / 2 - 60, Width, 36), UiTheme.TextPrimaryDark,
                TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(e.Graphics, message, AppFonts.Body(10F),
                new Rectangle(0, Height / 2 - 18, Width, 60), UiTheme.TextSecondaryDark,
                TextFormatFlags.HorizontalCenter);
            return;
        }

        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int alpha = 150 + (int)(60 * Math.Sin(step / 6.0));
        using SolidBrush brush = new(Color.FromArgb(alpha, UiTheme.SurfaceDarkHover));
        int gap = 12, tileWidth = (Width - 32 - 6 * gap) / 7;
        for (int i = 0; i < 7; i++)
            Fill(e.Graphics, brush, new Rectangle(16 + i * (tileWidth + gap), 12, tileWidth, 104));
        int left = (int)((Width - 32) * 0.6), rest = Math.Max(120, Height - 150);
        Fill(e.Graphics, brush, new Rectangle(16, 130, left - gap, rest / 2));
        Fill(e.Graphics, brush, new Rectangle(16 + left, 130, Width - 32 - left, rest / 2));
        Fill(e.Graphics, brush, new Rectangle(16, 142 + rest / 2, Width - 32, rest / 2 - 12));
    }

    private static void Fill(Graphics graphics, Brush brush, Rectangle bounds)
    {
        if (bounds.Width < 10 || bounds.Height < 10)
            return;
        using var path = Drawing.RoundedRectangle(bounds, 10);
        graphics.FillPath(brush, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            pulse.Dispose();
        base.Dispose(disposing);
    }
}
