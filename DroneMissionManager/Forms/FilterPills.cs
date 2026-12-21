using System.Drawing.Drawing2D;
using DevExpress.Data.Filtering;
using DevExpress.XtraEditors;

namespace DroneMissionManager.Forms;

// Liste üstündeki hızlı süzme düğmeleri. Sayılar o anki kayıtlardan hesaplanır.
public sealed record FilterPill<TRow>(string Caption, Func<TRow, bool>? Match = null, StatusKind Kind = StatusKind.Neutral);

internal sealed class FilterPills<TRow> : FlowLayoutPanel, IThemeAware where TRow : Services.IRow
{
    private readonly List<(FilterPill<TRow> Pill, PillButton Button)> items = new();
    private IReadOnlyList<TRow> rows = Array.Empty<TRow>();

    public event Action<CriteriaOperator?>? FilterChanged;

    public FilterPills(IEnumerable<FilterPill<TRow>> pills)
    {
        Dock = DockStyle.Top;
        Height = UiKit.Scale(44);
        Padding = new Padding(0, 2, 0, 6);
        WrapContents = false;
        foreach (FilterPill<TRow> pill in pills.Prepend(new FilterPill<TRow>("Tümü")))
        {
            PillButton button = new(pill.Kind) { Checked = items.Count == 0 };
            button.Click += (sender, e) => Select(button);
            items.Add((pill, button));
            Controls.Add(button);
        }
        ApplyTheme(UiTheme.IsDark);
    }

    public void SetRows(IReadOnlyList<TRow> data)
    {
        rows = data;
        foreach (var (pill, button) in items)
        {
            button.Text = $"{pill.Caption}  {(pill.Match == null ? rows.Count : rows.Count(pill.Match))}";
            button.Width = TextRenderer.MeasureText(button.Text, button.Font).Width + UiKit.Scale(pill.Kind == StatusKind.Neutral ? 28 : 40);
        }
        Raise();     // yeni kayıtlar seçili süzgece göre yeniden süzülür
    }

    public void Reset() => Select(items[0].Button);

    private void Select(PillButton button)
    {
        foreach (var item in items)
            item.Button.Checked = item.Button == button;
        Raise();
    }

    private void Raise()
    {
        FilterPill<TRow> pill = items.First(item => item.Button.Checked).Pill;
        FilterChanged?.Invoke(pill.Match == null
            ? null
            : new InOperator("Id", rows.Where(pill.Match).Select(row => (object)row.Id).DefaultIfEmpty(-1)));
    }

    public void ApplyTheme(bool dark)
    {
        BackColor = UiTheme.Workspace;
        foreach (var item in items)
            item.Button.Invalidate();
    }
}

// Yuvarlak süzme düğmesi; seçiliyse vurgu rengiyle dolar.
internal sealed class PillButton : SimpleButton
{
    private readonly StatusKind kind;
    private bool hot;
    private bool isChecked;

    public PillButton(StatusKind kind)
    {
        this.kind = kind;
        Height = UiKit.Scale(32);
        Margin = new Padding(0, 0, UiKit.Scale(8), 0);
        Font = AppFonts.Body(9F, FontStyle.Bold);
        Cursor = Cursors.Hand;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => isChecked;
        set { isChecked = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { hot = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; base.OnMouseLeave(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        graphics.Clear(Parent?.BackColor ?? UiTheme.Workspace);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle bounds = new(0, 0, Width - 1, Height - 1);
        Color fill = isChecked ? UiTheme.Blue100 : hot ? UiTheme.SurfaceDarkHover : UiTheme.SurfaceDark;
        Color border = isChecked || hot ? UiTheme.Cyan : UiTheme.BorderDark;
        using (GraphicsPath path = Drawing.RoundedRectangle(bounds, bounds.Height / 2))
        using (SolidBrush brush = new(fill))
        using (Pen pen = new(border, isChecked ? 1.5F : 1F))
        {
            graphics.FillPath(brush, path);
            graphics.DrawPath(pen, path);
        }

        int left = UiKit.Scale(14);
        if (kind != StatusKind.Neutral)
        {
            int dot = UiKit.Scale(8);
            using SolidBrush brush = new(StatusStyle.ColorOf(kind));
            graphics.FillEllipse(brush, left, (Height - dot) / 2, dot, dot);
            left += dot + UiKit.Scale(6);
        }
        TextRenderer.DrawText(graphics, Text, Font, new Rectangle(left, 0, Width - left - 6, Height),
            isChecked ? UiTheme.TextPrimaryDark : UiTheme.TextSecondaryDark,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}
