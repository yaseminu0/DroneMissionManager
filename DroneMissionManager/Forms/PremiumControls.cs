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
    private const int Radius = 12;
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
        set
        {
            // Başlık sonradan verilirse üstte onun için yer açılır.
            if (title.Length == 0 && value.Length > 0)
                Padding = new Padding(Padding.Left, HeaderHeight, Padding.Right, Padding.Bottom);
            title = value;
            Invalidate();
        }
    }

    // Başlığın sağında görünen kısa açıklama.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Note
    {
        get => note;
        set { note = value; Invalidate(); }
    }

    public virtual void ApplyTheme(bool dark)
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
            // Üst kenarda ince bir ışık: yüzey zeminden bir kat yukarıda görünür.
            using (LinearGradientBrush glow = new(new Rectangle(0, 0, Width, HeaderHeight + 1),
                       Color.FromArgb(UiTheme.IsDark ? 16 : 0, Color.White), Color.FromArgb(0, Color.White), 90F))
                graphics.FillPath(glow, path);
            graphics.DrawPath(border, path);
        }

        if (title.Length == 0)
            return;
        using (Pen line = new(Color.FromArgb(150, UiTheme.BorderDark)))
            graphics.DrawLine(line, 14, HeaderHeight - 5, Width - 15, HeaderHeight - 5);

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
        bool brand = Enabled && Tag as string == "primary";
        if (hot && Enabled)
            start = filled ? ControlPaint.Light(start, 0.15f) : UiTheme.Blue100;
        Color end = filled ? ControlPaint.Dark(start, pressed ? 0.12f : 0.02f) : start;
        if (brand)
        {
            // Ana işlem: elektrik mavisinden camgöbeğine.
            start = hot ? ControlPaint.Light(UiTheme.GradientStart, 0.12f) : UiTheme.GradientStart;
            end = pressed ? ControlPaint.Dark(UiTheme.GradientEnd, 0.1f) : UiTheme.GradientEnd;
        }

        Rectangle bounds = new(0, 0, Width - 1, Height - 1);
        using GraphicsPath path = Drawing.RoundedRectangle(bounds, 8);
        using LinearGradientBrush fill = new(new Rectangle(0, 0, Width + 1, Height + 1), start, end, brand ? 0F : 90F);
        using Pen border = new(Focused && Enabled ? UiTheme.Blue700 : filled ? end : UiTheme.BorderDark);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(border, path);

        Rectangle area = Rectangle.Inflate(bounds, -6, 0);
        if (ImageOptions.SvgImage != null && Text.Length == 0)
        {
            int size = Math.Min(UiKit.Scale(18), Math.Min(Width, Height) - 8);
            using Image glyph = DevExpress.Utils.Svg.SvgBitmap.Create(ImageOptions.SvgImage)
                .Render(new Size(size, size), null, DevExpress.Utils.DefaultBoolean.True, DevExpress.Utils.DefaultBoolean.False);
            e.Graphics.DrawImage(glyph, (Width - size) / 2, (Height - size) / 2, size, size);
            return;
        }
        if (ImageOptions.SvgImage != null && Width > UiKit.Scale(90))
        {
            // Simge yazının solunda, ikisi birlikte ortalanır.
            int icon = UiKit.Scale(16), gap = UiKit.Scale(7);
            int textWidth = Math.Min(area.Width - icon - gap, TextRenderer.MeasureText(Text, Appearance.Font).Width);
            int left = area.X + Math.Max(0, (area.Width - icon - gap - textWidth) / 2);
            using (Image glyph = DevExpress.Utils.Svg.SvgBitmap.Create(ImageOptions.SvgImage)
                       .Render(new Size(icon, icon), null, DevExpress.Utils.DefaultBoolean.True, DevExpress.Utils.DefaultBoolean.False))
                e.Graphics.DrawImage(glyph, left, (Height - icon) / 2, icon, icon);
            area = new Rectangle(left + icon + gap, 0, textWidth + 2, Height);
            TextRenderer.DrawText(e.Graphics, Text, Appearance.Font, area, text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            return;
        }
        TextRenderer.DrawText(e.Graphics, Text, Appearance.Font, area, text,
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
        .summary { padding: 10px 12px; border-radius: 10px; background-color: %raised%; border: 1px solid %border%; display: flex; flex-direction: column; }
        """;

    // Kullanıcı verisi şablona girmeden önce etkisiz hale getirilir.
    public static string Text(string? value) =>
        // DevExpress HTML'i &amp; ve &quot; adlarını çözmez, sayısal karşılıklarını çözer.
        WebUtility.HtmlEncode(value ?? "").Replace("&amp;", "&#38;").Replace("&quot;", "&#34;").Replace("$", "&#36;").Replace("\r\n", "<br>").Replace("\n", "<br>");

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
