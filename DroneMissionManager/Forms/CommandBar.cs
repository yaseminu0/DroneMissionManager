using System.Drawing.Drawing2D;
using DevExpress.Utils;
using DevExpress.Utils.Svg;

namespace DroneMissionManager.Forms;

// İnce komut çubuğu: sayfanın komutları solda, görünüm komutları sağda.
// Düğmeler yuvarlak köşeli "hap" biçimindedir; üzerine gelince Türkçe ipucu gösterilir.
// Genişlik yetmezse önce görünüm komutlarının, sonra bütün komutların yazısı gizlenir.
public sealed class CommandBar : Control
{
    public sealed class Item
    {
        internal Item(PageCommand command, bool trailing)
        {
            Command = command;
            Trailing = trailing;
        }

        public PageCommand Command { get; }
        public bool Trailing { get; }
        public string Caption => Command.Caption;
        public bool Enabled => Command.CanExecute();
        internal Rectangle Bounds { get; set; }
        internal bool ShowsCaption { get; set; } = true;

        public void PerformClick()
        {
            if (Enabled)
                Command.Execute();
        }
    }

    private readonly List<Item> items = new();
    private readonly ToolTipController tips = new() { AllowHtmlText = true, InitialDelay = 350 };
    private readonly Dictionary<(string, Color, int), Image> icons = new();
    private Item? hot;
    private Item? pressed;

    public CommandBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Top;
        Height = UiKit.Scale(48);
        tips.SetToolTipIconType(this, ToolTipIconType.None);
    }

    public IReadOnlyList<Item> Items => items;

    public Item? Find(string caption) => items.FirstOrDefault(item => item.Caption == caption);

    public void SetCommands(IEnumerable<PageCommand> page, IEnumerable<PageCommand> view)
    {
        items.Clear();
        items.AddRange(page.Select(command => new Item(command, false)));
        items.AddRange(view.Select(command => new Item(command, true)));
        hot = pressed = null;
        tips.HideHint();
        Arrange();
        Invalidate();
    }

    // Tema değişince simgeler yeni renkle üretilir.
    public void ApplyTheme()
    {
        foreach (Image image in icons.Values)
            image.Dispose();
        icons.Clear();
        Invalidate();
    }

    public void RefreshStates() => Invalidate();

    private Font CaptionFont => AppFonts.Body(9F, FontStyle.Regular);

    private void Arrange()
    {
        int gap = UiKit.Scale(4), separator = UiKit.Scale(17), height = UiKit.Scale(34);
        int top = (Height - height) / 2;

        int Width(Item item) => UiKit.Scale(item.ShowsCaption ? 40 : 34) +
                                (item.ShowsCaption ? TextRenderer.MeasureText(item.Caption, CaptionFont).Width : 0);
        int Needed()
        {
            int total = UiKit.Scale(36), groups = 0;
            string? group = null;
            foreach (Item item in items)
            {
                if (!item.Trailing && group != null && item.Command.Group != group)
                    groups++;
                group = item.Trailing ? group : item.Command.Group;
                total += Width(item) + gap;
            }
            return total + groups * separator + UiKit.Scale(24);
        }

        // Sığmazsa yazılar sırayla gizlenir: önce görünüm komutları, sonra sondaki gruplar.
        // İlk grubun (çoğunlukla kayıt komutları) yazısı en son gider; simgeler hep kalır.
        foreach (Item item in items)
            item.ShowsCaption = true;
        List<List<Item>> steps = new() { items.Where(i => i.Trailing).ToList() };
        steps.AddRange(items.Where(i => !i.Trailing).GroupBy(i => i.Command.Group).Reverse().Select(g => g.ToList()));
        foreach (List<Item> step in steps)
        {
            if (Needed() <= base.Width)
                break;
            foreach (Item item in step)
                item.ShowsCaption = false;
        }

        int x = UiKit.Scale(18);
        string? current = null;
        foreach (Item item in items.Where(i => !i.Trailing))
        {
            if (current != null && item.Command.Group != current)
                x += separator;
            current = item.Command.Group;
            item.Bounds = new Rectangle(x, top, Width(item), height);
            x += item.Bounds.Width + gap;
        }
        int right = base.Width - UiKit.Scale(18);
        foreach (Item item in items.Where(i => i.Trailing).Reverse())
        {
            int width = Width(item);
            item.Bounds = new Rectangle(right - width, top, width, height);
            right -= width + gap;
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Arrange();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(UiTheme.Navy800);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (Pen line = new(UiTheme.BorderDark))
            g.DrawLine(line, 0, Height - 1, base.Width, Height - 1);

        string? current = null;
        foreach (Item item in items)
        {
            if (!item.Trailing && current != null && item.Command.Group != current)
            {
                int x = item.Bounds.Left - UiKit.Scale(10);
                using Pen divider = new(UiTheme.BorderDark);
                g.DrawLine(divider, x, item.Bounds.Top + UiKit.Scale(7), x, item.Bounds.Bottom - UiKit.Scale(7));
            }
            if (!item.Trailing)
                current = item.Command.Group;
            DrawItem(g, item);
        }
    }

    private void DrawItem(Graphics g, Item item)
    {
        bool enabled = item.Enabled;
        Rectangle box = item.Bounds;
        if (enabled && (item == hot || item == pressed))
        {
            using GraphicsPath pill = Drawing.RoundedRectangle(box, UiKit.Scale(9));
            using SolidBrush fill = new(item == pressed ? UiTheme.SelectedDark : UiTheme.SurfaceDarkHover);
            g.FillPath(fill, pill);
            using Pen edge = new(Color.FromArgb(90, UiTheme.Cyan));
            g.DrawPath(edge, pill);
        }

        Color ink = enabled ? UiTheme.TextPrimaryDark : Color.FromArgb(110, UiTheme.TextSecondaryDark);
        Color iconInk = enabled ? (item == hot ? UiTheme.Cyan : UiTheme.IconColor) : Color.FromArgb(110, UiTheme.TextSecondaryDark);
        int size = UiKit.Scale(17);
        int iconX = item.ShowsCaption ? box.X + UiKit.Scale(11) : box.X + (box.Width - size) / 2;
        g.DrawImage(Icon(item.Command.Icon, iconInk, size), iconX, box.Y + (box.Height - size) / 2, size, size);
        if (item.ShowsCaption)
            TextRenderer.DrawText(g, item.Caption, CaptionFont,
                new Rectangle(iconX + size + UiKit.Scale(7), box.Y, box.Width, box.Height), ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private Image Icon(string name, Color color, int size)
    {
        if (!icons.TryGetValue((name, color, size), out Image? image))
        {
            SvgImage svg = AppIcons.Get(name, color);
            image = SvgBitmap.Create(svg).Render(new Size(size, size), null, DefaultBoolean.True, DefaultBoolean.False);
            icons[(name, color, size)] = image;
        }
        return image;
    }

    private Item? HitTest(Point point) => items.FirstOrDefault(item => item.Bounds.Contains(point));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Item? item = HitTest(e.Location);
        if (item == hot)
            return;
        hot = item;
        Cursor = item != null && item.Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
        tips.HideHint();
        if (item == null)
            return;
        string hint = item.Command.Hint.Length > 0 ? item.Command.Hint : item.Caption;
        if (!item.Enabled)
            hint += "<br><i>Şu anda kullanılamaz.</i>";
        ToolTipControllerShowEventArgs args = new()
        {
            Title = item.Caption,
            ToolTip = hint,
            ToolTipLocation = ToolTipLocation.BottomCenter,
            AllowHtmlText = DefaultBoolean.True
        };
        tips.ShowHint(args, PointToScreen(new Point(item.Bounds.X + item.Bounds.Width / 2, item.Bounds.Bottom + 2)));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hot = pressed = null;
        tips.HideHint();
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        pressed = HitTest(e.Location);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Item? item = pressed;
        pressed = null;
        Invalidate();
        tips.HideHint();
        // Komut, tıklama olayı bittikten sonra çalışır; komut sayfayı değiştirebilir.
        if (item != null && item == HitTest(e.Location) && item.Enabled)
            BeginInvoke(item.PerformClick);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (Image image in icons.Values)
                image.Dispose();
            tips.Dispose();
        }
        base.Dispose(disposing);
    }
}
