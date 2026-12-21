using DevExpress.XtraEditors;

namespace DroneMissionManager.Forms;

internal sealed class PageHeader : PanelControl, IThemeAware
{
    public LabelControl Title { get; } = new();
    public LabelControl Subtitle { get; } = new();
    public LabelControl Context { get; } = new();

    public PageHeader(string title, string subtitle)
    {
        Dock = DockStyle.Top;
        Height = 88;
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
        Padding = new Padding(24, 10, 24, 10);

        Title.Text = title;
        Title.Dock = DockStyle.Fill;
        Title.AutoSizeMode = LabelAutoSizeMode.None;
        UiTheme.ConfigureLabel(Title, 21F, FontStyle.Bold, UiTheme.TextPrimaryDark);

        Subtitle.Text = subtitle;
        Subtitle.Dock = DockStyle.Fill;
        Subtitle.AutoSizeMode = LabelAutoSizeMode.None;
        UiTheme.ConfigureLabel(Subtitle, 9.5F, FontStyle.Regular, UiTheme.TextSecondaryDark);

        Context.Text = "DRONE MISSION CONTROL";
        Context.Dock = DockStyle.Fill;
        Context.AutoSizeMode = LabelAutoSizeMode.None;
        Context.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;
        Context.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        Context.Appearance.Options.UseTextOptions = true;
        UiTheme.ConfigureLabel(Context, 8.5F, FontStyle.Bold, UiTheme.Blue600);

        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = UiTheme.Workspace,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 72));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        layout.Controls.Add(Title, 0, 0);
        layout.Controls.Add(Subtitle, 0, 1);
        layout.Controls.Add(Context, 1, 0);
        layout.SetRowSpan(Context, 2);
        Controls.Add(layout);
    }

    public void ApplyTheme(bool dark)
    {
        Appearance.BackColor = UiTheme.Workspace;
        Appearance.Options.UseBackColor = true;
        Title.Appearance.ForeColor = UiTheme.TextPrimaryDark;
        Subtitle.Appearance.ForeColor = UiTheme.TextSecondaryDark;
        Context.Appearance.ForeColor = UiTheme.Blue600;
    }
}

internal sealed class StatusBadge : LabelControl, IThemeAware
{
    private readonly string tone;

    public StatusBadge(string text, Color background, Color foreground)
    {
        tone = background == UiTheme.Green100 ? "success"
            : background == UiTheme.Amber100 ? "warning"
            : background == UiTheme.Red100 ? "danger"
            : background == UiTheme.Blue100 ? "accent"
            : "neutral";
        Text = $"  {text}  ";
        AutoSizeMode = LabelAutoSizeMode.None;
        Height = 26;
        Width = 128;
        Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        Appearance.Options.UseFont = true;
        Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        Appearance.Options.UseTextOptions = true;
        ApplyTheme(UiTheme.IsDark);
    }

    public void ApplyTheme(bool dark)
    {
        (Color background, Color foreground) = tone switch
        {
            "success" => (UiTheme.Green100, UiTheme.Green600),
            "warning" => (UiTheme.Amber100, UiTheme.Amber600),
            "danger" => (UiTheme.Red100, UiTheme.Red600),
            "accent" => (UiTheme.Blue100, UiTheme.Blue600),
            _ => (UiTheme.SurfaceDarkHover, UiTheme.TextSecondaryDark)
        };
        Appearance.BackColor = background;
        Appearance.ForeColor = foreground;
        Appearance.Options.UseBackColor = true;
        Appearance.Options.UseForeColor = true;
    }
}

internal sealed class AppMetricCard : PanelControl, IThemeAware
{
    private readonly LabelControl titleLabel = new();
    private readonly LabelControl valueLabel = new();
    private readonly LabelControl subtitleLabel = new();
    private readonly PanelControl accentBar = new();
    private readonly TableLayoutPanel textLayout;
    private readonly string accentTone;

    public AppMetricCard(string title, string value, string subtitle, Color accent)
    {
        accentTone = accent == UiTheme.Green600 ? "success"
            : accent == UiTheme.Amber600 ? "warning"
            : accent == UiTheme.Red600 ? "danger"
            : "accent";
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;
        Padding = new Padding(16, 11, 14, 11);

        accentBar.Dock = DockStyle.Left;
        accentBar.Width = 4;
        accentBar.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;

        titleLabel.Text = title;
        titleLabel.Dock = DockStyle.Fill;
        titleLabel.AutoSizeMode = LabelAutoSizeMode.None;
        UiTheme.ConfigureLabel(titleLabel, 9.5F, FontStyle.Bold, UiTheme.TextSecondaryDark);

        valueLabel.Text = value;
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.AutoSizeMode = LabelAutoSizeMode.None;
        UiTheme.ConfigureLabel(valueLabel, 25F, FontStyle.Bold, UiTheme.TextPrimaryDark);

        subtitleLabel.Text = subtitle;
        subtitleLabel.Dock = DockStyle.Fill;
        subtitleLabel.AutoSizeMode = LabelAutoSizeMode.None;
        UiTheme.ConfigureLabel(subtitleLabel, 8.5F, FontStyle.Regular, UiTheme.TextSecondaryDark);

        textLayout = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UiTheme.White,
            Margin = Padding.Empty
        };
        textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 28));
        textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 24));
        textLayout.Controls.Add(titleLabel, 0, 0);
        textLayout.Controls.Add(valueLabel, 0, 1);
        textLayout.Controls.Add(subtitleLabel, 0, 2);
        Controls.Add(textLayout);
        Controls.Add(accentBar);
        ApplyTheme(UiTheme.IsDark);
    }

    public void ApplyTheme(bool dark)
    {
        Appearance.BackColor = UiTheme.White;
        Appearance.BorderColor = UiTheme.BorderDark;
        Appearance.Options.UseBackColor = true;
        Appearance.Options.UseBorderColor = true;
        accentBar.Appearance.BackColor = accentTone switch
        {
            "success" => UiTheme.Green600,
            "warning" => UiTheme.Amber600,
            "danger" => UiTheme.Red600,
            _ => UiTheme.Blue600
        };
        accentBar.Appearance.Options.UseBackColor = true;
        titleLabel.Appearance.ForeColor = UiTheme.TextSecondaryDark;
        valueLabel.Appearance.ForeColor = UiTheme.TextPrimaryDark;
        subtitleLabel.Appearance.ForeColor = UiTheme.TextSecondaryDark;
        textLayout.BackColor = UiTheme.White;
    }
}

internal sealed class LocalImagePlaceholder : PanelControl, IThemeAware
{
    private readonly PictureEdit picture = new();
    private readonly LabelControl placeholder = new();

    public LocalImagePlaceholder(string assetPath)
    {
        Dock = DockStyle.Fill;
        BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;
        Padding = new Padding(8);

        picture.Dock = DockStyle.Fill;
        picture.Properties.SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom;
        picture.Properties.ShowMenu = false;
        picture.Properties.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;

        placeholder.Text = "Görsel mevcut değil";
        placeholder.Dock = DockStyle.Fill;
        placeholder.AutoSizeMode = LabelAutoSizeMode.None;
        placeholder.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        placeholder.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        placeholder.Appearance.Options.UseTextOptions = true;
        UiTheme.ConfigureLabel(placeholder, 9.5F, FontStyle.Regular, UiTheme.TextSecondaryDark);

        Controls.Add(placeholder);
        Controls.Add(picture);

        if (File.Exists(assetPath))
        {
            using Image source = Image.FromFile(assetPath);
            picture.Image = new Bitmap(source);
            placeholder.Visible = false;
        }

        ApplyTheme(UiTheme.IsDark);
    }

    public void ApplyTheme(bool dark)
    {
        Appearance.BackColor = UiTheme.White;
        Appearance.BorderColor = UiTheme.BorderDark;
        Appearance.Options.UseBackColor = true;
        Appearance.Options.UseBorderColor = true;
        placeholder.Appearance.ForeColor = UiTheme.TextSecondaryDark;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            picture.Image?.Dispose();
        base.Dispose(disposing);
    }
}
