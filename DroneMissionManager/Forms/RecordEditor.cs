using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using DevExpress.XtraTab;

namespace DroneMissionManager.Forms;

// Sayfanın sağındaki kayıt formu: sekmeler, bilgi şeridi, hata alanı ve işlem düğmeleri.
// Hata olursa yazılanlar silinmez; mesaj formun içinde görünür.
internal sealed class RecordEditor : CardPanel
{
    private readonly XtraTabControl tabs = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<string, LayoutControl> layouts = new();
    private readonly LabelControl notice = CreateBanner();
    private readonly LabelControl error = CreateBanner();
    private readonly TableLayoutPanel actions = new() { Dock = DockStyle.Bottom, ColumnCount = 2, RowCount = 3 };
    private StatusKind noticeKind;

    public RecordEditor(string title) : base(title)
    {
        Dock = DockStyle.Right;
        Width = UiKit.Scale(330);
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actions.Height = UiKit.Scale(124);
        for (int row = 0; row < 3; row++)
            actions.RowStyles.Add(new RowStyle(SizeType.Absolute, UiKit.Scale(41)));
        error.Dock = DockStyle.Bottom;
        notice.Dock = DockStyle.Top;
        error.Visible = notice.Visible = false;

        Controls.Add(tabs);
        Controls.Add(notice);
        Controls.Add(error);
        Controls.Add(actions);
        tabs.BringToFront();
        ApplyColors();
    }

    public IEnumerable<BaseEdit> Inputs => layouts.Values.SelectMany(layout => layout.Controls.OfType<BaseEdit>());

    public void AddField(string tab, string caption, Control control)
    {
        LayoutControlItem item = LayoutFor(tab).AddItem(caption, control);
        item.TextLocation = DevExpress.Utils.Locations.Top;
        item.Padding = new DevExpress.XtraLayout.Utils.Padding(2, 2, 4, 6);
        item.AppearanceItemCaption.Font = AppFonts.Body(8.75F, FontStyle.Bold);
        item.AppearanceItemCaption.Options.UseFont = true;
        if (control is MemoEdit memo)
        {
            memo.Properties.ScrollBars = ScrollBars.Vertical;
            item.SizeConstraintsType = SizeConstraintsType.Custom;
            item.MinSize = new Size(100, UiKit.Scale(74));
            item.MaxSize = new Size(0, UiKit.Scale(96));
        }
        if (control is BaseEdit input)
            UiTheme.ConfigureInput(input);
    }

    // Salt okunur bilgi sekmesi (ör. ayrıntılar, telemetri).
    public void AddView(string tab, Control view)
    {
        XtraTabPage page = new() { Text = tab, Padding = new Padding(2, 8, 2, 2) };
        view.Dock = DockStyle.Fill;
        page.Controls.Add(view);
        tabs.TabPages.Add(page);
    }

    public void ShowTab(int index) => tabs.SelectedTabPageIndex = Math.Clamp(index, 0, tabs.TabPages.Count - 1);

    public void FocusFirstInput()
    {
        ShowTab(0);
        Inputs.FirstOrDefault(input => !input.Properties.ReadOnly)?.Focus();
    }

    // Düğme sayfa komutunu çalıştırır; döndürülen eylem etkinliğini yeniler.
    public Action AddAction(PageCommand command, string role, bool wide = false)
    {
        SimpleButton button = UiKit.CreateButton(command.Caption, command.Execute, role);
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(3, 4, 3, 2);
        button.ImageOptions.SvgImage = AppIcons.Get(command.Icon, role == "secondary" ? UiTheme.IconColor : Color.White);
        button.ImageOptions.SvgImageSize = new Size(16, 16);
        button.ToolTip = command.Hint;
        actions.Controls.Add(button);
        if (wide)
            actions.SetColumnSpan(button, 2);
        return () => button.Enabled = command.CanExecute();
    }

    public void SetNotice(string text, StatusKind kind)
    {
        noticeKind = kind;
        notice.Text = $"{StatusStyle.SymbolOf(kind)}  {text}";
        notice.Visible = text.Length > 0;
        ApplyColors();
    }

    public void ShowError(string message)
    {
        error.Text = $"✕  {message}";
        error.Visible = true;
    }

    public void ClearError() => error.Visible = false;

    public string ErrorText => error.Visible ? error.Text : "";

    public override void ApplyTheme(bool dark)
    {
        base.ApplyTheme(dark);
        ApplyColors();
    }

    private void ApplyColors()
    {
        if (notice == null)
            return;    // temel sınıf kurucusu çağırdığında alanlar henüz hazır değildir
        Tint(notice, StatusStyle.SoftColorOf(noticeKind), StatusStyle.ColorOf(noticeKind));
        Tint(error, UiTheme.Red100, UiTheme.Red600);
        actions.BackColor = UiTheme.SurfaceDark;
        foreach (LayoutControl layout in layouts.Values)
        {
            layout.BackColor = UiTheme.SurfaceDark;
            foreach (BaseEdit input in layout.Controls.OfType<BaseEdit>())
                UiTheme.ConfigureInput(input);
        }
    }

    private static void Tint(LabelControl label, Color back, Color fore)
    {
        label.Appearance.BackColor = back;
        label.Appearance.ForeColor = fore;
        label.Appearance.Options.UseBackColor = label.Appearance.Options.UseForeColor = true;
    }

    private LayoutControl LayoutFor(string tab)
    {
        if (layouts.TryGetValue(tab, out LayoutControl? layout))
            return layout;

        layout = new LayoutControl { Dock = DockStyle.Fill, BackColor = UiTheme.SurfaceDark };
        layout.Root.GroupBordersVisible = false;
        layout.Root.Padding = new DevExpress.XtraLayout.Utils.Padding(0);
        layouts[tab] = layout;
        XtraTabPage page = new() { Text = tab, Padding = new Padding(0, 6, 0, 0) };
        page.Controls.Add(layout);
        tabs.TabPages.Add(page);
        return layout;
    }

    private static LabelControl CreateBanner()
    {
        LabelControl label = new()
        {
            AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(10, 7, 10, 7)
        };
        label.Appearance.Font = AppFonts.Body(9F, FontStyle.Bold);
        label.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        label.Appearance.Options.UseFont = label.Appearance.Options.UseTextOptions = true;
        label.Tag = "banner";      // tema yazı rengini değiştirmesin
        return label;
    }
}
