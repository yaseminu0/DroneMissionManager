using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Net;
using DevExpress.Utils.Html;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace DroneMissionManager.Forms;

// Yuvarlak köşeli, başlıklı yüzey. Tüm sayfalardaki kartların ortak sınıfıdır.
internal class CardPanel : PanelControl, IThemeAware
{
    private const int Radius = 10;
    private const int HeaderHeight = 42;
    private string title = "";
    private string note = "";

    public CardPanel(string title = "", Control? body = null, int padding = 14)
    {
        this.title = title;
        BorderStyle = BorderStyles.NoBorder;
        Dock = DockStyle.Fill;
        Padding = new Padding(padding, title.Length > 0 ? HeaderHeight : padding, padding, padding);
        DoubleBuffered = true;
        ApplyTheme(UiTheme.IsDark);

        if (body != null)
        {
            body.Dock = DockStyle.Fill;
            Controls.Add(body);
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title
    {
        get => title;
        set { title = value; Invalidate(); }
    }

    // Başlığın sağında görünen kısa açıklama.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Note
    {
        get => note;
        set { note = value; Invalidate(); }
    }

    public void ApplyTheme(bool dark)
    {
        Appearance.BackColor = UiTheme.SurfaceDark;   // içteki kontroller bu rengi devralır
        Appearance.Options.UseBackColor = true;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        graphics.Clear(Parent is CardPanel ? UiTheme.SurfaceDark : UiTheme.Workspace);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        Rectangle bounds = new(0, 0, Width - 1, Height - 1);
        using (GraphicsPath path = Drawing.RoundedRectangle(bounds, Radius))
        using (SolidBrush fill = new(UiTheme.SurfaceDark))
        using (Pen border = new(UiTheme.BorderDark))
        {
            graphics.FillPath(fill, path);
            graphics.DrawPath(border, path);
        }

        if (title.Length == 0)
            return;

        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                                      TextFormatFlags.NoPrefix;
        Font titleFont = AppFonts.Heading(11F);
        int titleWidth = Math.Min(Width - 28, TextRenderer.MeasureText(title, titleFont).Width);
        TextRenderer.DrawText(graphics, title, titleFont,
            new Rectangle(14, 4, titleWidth, HeaderHeight - 6), UiTheme.TextPrimaryDark, flags);

        int noteWidth = Width - titleWidth - 44;
        if (note.Length > 0 && noteWidth > 60)
            TextRenderer.DrawText(graphics, note, AppFonts.Body(8.5F),
                new Rectangle(titleWidth + 30, 4, noteWidth, HeaderHeight - 6),
                UiTheme.TextSecondaryDark, flags | TextFormatFlags.Right);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Invalidate();
    }
}

// Yuvarlak köşeli düğme; ana işlemler renk geçişlidir. Rolü Tag özelliğinde tutulur.
internal sealed class ActionButton : SimpleButton
{
    private bool hot;
    private bool pressed;

    protected override void OnMouseEnter(EventArgs e) { hot = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hot = pressed = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = true; base.OnMouseDown(e); Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; base.OnMouseUp(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color parent = Parent is CardPanel ? UiTheme.SurfaceDark : Parent?.BackColor ?? UiTheme.Workspace;
        e.Graphics.Clear(parent);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        Color start = Enabled ? Appearance.BackColor : UiTheme.SurfaceDarkHover;
        Color text = Enabled ? Appearance.ForeColor : UiTheme.TextSecondaryDark;
        bool filled = Enabled && Tag as string is not (null or "secondary");
        if (hot && Enabled)
            start = filled ? ControlPaint.Light(start, 0.15f) : UiTheme.Blue100;
        Color end = filled ? ControlPaint.Dark(start, pressed ? 0.12f : 0.02f) : start;

        Rectangle bounds = new(0, 0, Width - 1, Height - 1);
        using GraphicsPath path = Drawing.RoundedRectangle(bounds, 8);
        using LinearGradientBrush fill = new(new Rectangle(0, 0, Width, Height + 1), start, end, 90F);
        using Pen border = new(Focused && Enabled ? UiTheme.Blue700 : filled ? end : UiTheme.BorderDark);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(border, path);

        TextRenderer.DrawText(e.Graphics, Text, Appearance.Font, Rectangle.Inflate(bounds, -6, 0), text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// DevExpress HTML şablonlarının ortak biçim kuralları (renkler temadan gelir).
internal static class Html
{
    private const string Styles = """
        .page { padding: 2px; display: flex; flex-direction: column; color: %text%; font-size: 13px; }
        .card { background-color: %card%; border: 1px solid %border%; border-radius: 10px; display: flex; flex-direction: column; }
        .title { font-weight: bold; font-size: 16px; color: %text%; }
        .big { font-weight: bold; font-size: 22px; color: %text%; }
        .muted { color: %muted%; font-size: 12px; }
        .row { display: flex; flex-direction: row; align-items: center; }
        .between { justify-content: space-between; }
        .field { display: flex; flex-direction: row; justify-content: space-between; padding: 8px 0px; border-bottom: 1px solid %border%; }
        .label { color: %muted%; font-size: 12px; min-width: 92px; margin-right: 10px; }
        .value { color: %text%; text-align: right; }
        .badge { border-radius: 11px; padding: 3px 10px; font-size: 12px; font-weight: bold; white-space: nowrap; }
        .Good { color: %good%; background-color: %goodsoft%; }
        .Info { color: %info%; background-color: %infosoft%; }
        .Warning { color: %warning%; background-color: %warningsoft%; }
        .Critical { color: %critical%; background-color: %criticalsoft%; }
        .Neutral { color: %muted%; background-color: %hover%; }
        .track { background-color: %hover%; border-radius: 3px; height: 6px; width: 100%; }
        .bar { border-radius: 3px; height: 6px; }
        .barGood { background-color: %good%; } .barWarning { background-color: %warning%; } .barCritical { background-color: %critical%; }
        .barInfo { background-color: %info%; } .barNeutral { background-color: %muted%; }
        """;

    // Kullanıcı verisi şablona girmeden önce etkisiz hale getirilir.
    public static string Text(string? value) =>
        WebUtility.HtmlEncode(value ?? "").Replace("$", "&#36;").Replace("\r\n", "<br>").Replace("\n", "<br>");

    public static HtmlTemplate Template(string body, string extraStyles = "") =>
        new(body, Fill(Styles + extraStyles));

    public static string Badge(string text, StatusKind kind) =>
        $"<div class='badge {kind}'>{StatusStyle.SymbolOf(kind)} {Text(text)}</div>";

    public static string Field(string label, string value) =>
        $"<div class='field'><div class='label'>{Text(label)}</div><div class='value'>{Text(value)}</div></div>";

    private static string Fill(string styles)
    {
        foreach (var (name, color) in new Dictionary<string, Color>
        {
            ["text"] = UiTheme.TextPrimaryDark, ["muted"] = UiTheme.TextSecondaryDark,
            ["card"] = UiTheme.SurfaceDark, ["raised"] = UiTheme.SurfaceDarkElevated,
            ["hover"] = UiTheme.SurfaceDarkHover, ["border"] = UiTheme.BorderDark,
            ["workspace"] = UiTheme.Workspace, ["selected"] = UiTheme.SelectedDark,
            ["good"] = UiTheme.Green600, ["goodsoft"] = UiTheme.Green100,
            ["info"] = UiTheme.Blue600, ["infosoft"] = UiTheme.Blue100,
            ["warning"] = UiTheme.Amber600, ["warningsoft"] = UiTheme.Amber100,
            ["critical"] = UiTheme.Red600, ["criticalsoft"] = UiTheme.Red100
        })
            styles = styles.Replace($"%{name}%", ColorTranslator.ToHtml(color));
        return styles;
    }
}

// Şablonu tema değişince yeniden kuran HTML alanı.
internal sealed class HtmlView : HtmlContentControl, IThemeAware
{
    private Func<string>? body;
    private string styles = "";

    public HtmlView()
    {
        Dock = DockStyle.Fill;
        AutoScroll = true;
        ApplyTheme(UiTheme.IsDark);
    }

    public void Show(Func<string> content, string extraStyles = "")
    {
        body = content;
        styles = extraStyles;
        ApplyTheme(UiTheme.IsDark);
    }

    public void ApplyTheme(bool dark)
    {
        Appearance.BackColor = UiTheme.SurfaceDark;
        Appearance.Font = AppFonts.Installed(9.75F);
        BackColor = UiTheme.SurfaceDark;
        if (body == null)
            return;
        var template = Html.Template(body(), styles);
        HtmlTemplate.Template = template.Template;
        HtmlTemplate.Styles = template.Styles;
    }
}
