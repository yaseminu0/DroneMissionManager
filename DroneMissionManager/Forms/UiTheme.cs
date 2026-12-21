using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace DroneMissionManager.Forms;

internal interface IThemeAware
{
    void ApplyTheme(bool dark);
}

internal static class UiTheme
{
    private sealed record Palette(
        Color Sidebar,
        Color Workspace,
        Color Header,
        Color Card,
        Color CardRaised,
        Color Hover,
        Color Border,
        Color TextPrimary,
        Color TextSecondary,
        Color Accent,
        Color AccentHover,
        Color AccentSoft,
        Color Success,
        Color SuccessSoft,
        Color Warning,
        Color WarningSoft,
        Color Error,
        Color ErrorSoft,
        Color Violet,
        Color Selected,
        Color AlternateRow);

    private static readonly Palette Light = new(
        ColorTranslator.FromHtml("#101D31"),
        ColorTranslator.FromHtml("#F3F6FA"),
        ColorTranslator.FromHtml("#FFFFFF"),
        ColorTranslator.FromHtml("#FFFFFF"),
        ColorTranslator.FromHtml("#FFFFFF"),
        ColorTranslator.FromHtml("#EAF1F8"),
        ColorTranslator.FromHtml("#D8E1EC"),
        ColorTranslator.FromHtml("#172B46"),
        ColorTranslator.FromHtml("#64758B"),
        ColorTranslator.FromHtml("#2878D0"),
        ColorTranslator.FromHtml("#1F64AE"),
        ColorTranslator.FromHtml("#E6F1FD"),
        ColorTranslator.FromHtml("#159B75"),
        ColorTranslator.FromHtml("#E4F5EF"),
        ColorTranslator.FromHtml("#E99A32"),
        ColorTranslator.FromHtml("#FFF4E4"),
        ColorTranslator.FromHtml("#D94B4B"),
        ColorTranslator.FromHtml("#FCECEC"),
        ColorTranslator.FromHtml("#805AD5"),
        ColorTranslator.FromHtml("#E4F0FC"),
        ColorTranslator.FromHtml("#F7F9FC"));

    private static readonly Palette Dark = new(
        ColorTranslator.FromHtml("#101D31"),
        ColorTranslator.FromHtml("#121E30"),
        ColorTranslator.FromHtml("#18273B"),
        ColorTranslator.FromHtml("#1C2B40"),
        ColorTranslator.FromHtml("#22334A"),
        ColorTranslator.FromHtml("#2A3D57"),
        ColorTranslator.FromHtml("#34465E"),
        ColorTranslator.FromHtml("#EDF3FA"),
        ColorTranslator.FromHtml("#AAB9CB"),
        ColorTranslator.FromHtml("#4A99ED"),
        ColorTranslator.FromHtml("#6DACEF"),
        ColorTranslator.FromHtml("#233D5A"),
        ColorTranslator.FromHtml("#3AB88E"),
        ColorTranslator.FromHtml("#1D463C"),
        ColorTranslator.FromHtml("#F0AE52"),
        ColorTranslator.FromHtml("#4C3B25"),
        ColorTranslator.FromHtml("#F07676"),
        ColorTranslator.FromHtml("#4D2B35"),
        ColorTranslator.FromHtml("#A78BFA"),
        ColorTranslator.FromHtml("#244F82"),
        ColorTranslator.FromHtml("#1A293D"));

    private static Palette current = Light;

    public static bool IsDark { get; private set; }
    public static Font FamilyRegular { get; } = new("Segoe UI", 10F, FontStyle.Regular);
    public static Font FamilyMedium { get; } = new("Segoe UI", 10F, FontStyle.Bold);
    public static Font FamilyTitle { get; } = new("Segoe UI", 22F, FontStyle.Bold);
    public static Font FamilySection { get; } = new("Segoe UI", 14F, FontStyle.Bold);
    public static Font FamilyCardValue { get; } = new("Segoe UI", 26F, FontStyle.Bold);

    public static Color Navy950 => current.Sidebar;
    public static Color Navy900 => current.Workspace;
    public static Color Navy800 => current.Header;
    public static Color Slate700 => current.TextPrimary;
    public static Color Slate600 => current.TextSecondary;
    public static Color Slate500 => current.TextSecondary;
    public static Color Slate300 => current.TextSecondary;
    public static Color Slate200 => current.Border;
    public static Color Slate100 => IsDark ? Dark.Workspace : Light.Workspace;
    public static Color Workspace => current.Workspace;
    public static Color White => current.Card;
    public static Color Blue600 => current.Accent;
    public static Color Blue700 => current.AccentHover;
    public static Color Blue100 => current.AccentSoft;
    public static Color Green600 => current.Success;
    public static Color Green100 => current.SuccessSoft;
    public static Color Amber600 => current.Warning;
    public static Color Amber100 => current.WarningSoft;
    public static Color Red600 => current.Error;
    public static Color Red100 => current.ErrorSoft;
    public static Color Violet600 => current.Violet;
    public static Color SurfaceDark => current.Card;
    public static Color SurfaceDarkElevated => current.CardRaised;
    public static Color SurfaceDarkHover => current.Hover;
    public static Color BorderDark => current.Border;
    public static Color TextPrimaryDark => current.TextPrimary;
    public static Color TextSecondaryDark => current.TextSecondary;
    public static Color SelectedDark => current.Selected;

    public static void SetDarkMode(bool dark)
    {
        IsDark = dark;
        current = dark ? Dark : Light;
    }

    public static void ConfigureLabel(LabelControl label, float size, FontStyle style, Color color)
    {
        label.Appearance.Font = new Font("Segoe UI", size, style);
        label.Appearance.ForeColor = color;
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        label.Tag ??= GetTextRole(color);
    }

    public static void ConfigureInput(BaseEdit input)
    {
        input.BackColor = SurfaceDarkElevated;
        input.ForeColor = TextPrimaryDark;
        input.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        input.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;
        input.Tag ??= "input";

        if (input is TextEdit textEdit)
        {
            textEdit.Properties.Appearance.BackColor = SurfaceDarkElevated;
            textEdit.Properties.Appearance.ForeColor = TextPrimaryDark;
            textEdit.Properties.Appearance.Options.UseBackColor = true;
            textEdit.Properties.Appearance.Options.UseForeColor = true;
        }
        if (input is MemoEdit memoEdit)
        {
            memoEdit.Properties.Appearance.BackColor = SurfaceDarkElevated;
            memoEdit.Properties.Appearance.ForeColor = TextPrimaryDark;
            memoEdit.Properties.Appearance.Options.UseBackColor = true;
            memoEdit.Properties.Appearance.Options.UseForeColor = true;
        }
        if (input is ComboBoxEdit combo)
        {
            combo.Properties.Appearance.BackColor = SurfaceDarkElevated;
            combo.Properties.Appearance.ForeColor = TextPrimaryDark;
            combo.Properties.Appearance.Options.UseBackColor = true;
            combo.Properties.Appearance.Options.UseForeColor = true;
        }
        if (input is DateEdit date)
        {
            date.Properties.Appearance.BackColor = SurfaceDarkElevated;
            date.Properties.Appearance.ForeColor = TextPrimaryDark;
            date.Properties.Appearance.Options.UseBackColor = true;
            date.Properties.Appearance.Options.UseForeColor = true;
        }
    }

    public static void ApplyTheme(Control root, bool dark)
    {
        SetDarkMode(dark);
        Color workspace = Navy900;
        Color surface = SurfaceDarkElevated;
        Color primary = TextPrimaryDark;
        Color secondary = TextSecondaryDark;
        Color border = BorderDark;
        ApplyThemeToControl(root, workspace, surface, primary, secondary, border, dark);
    }

    private static void ApplyThemeToControl(
        Control control,
        Color workspace,
        Color surface,
        Color primary,
        Color secondary,
        Color border,
        bool dark)
    {
        if (control is IThemeAware themeAware)
        {
            themeAware.ApplyTheme(dark);
        }
        else if (control is GridControl grid)
        {
            grid.BackColor = surface;
            if (grid.MainView is GridView view)
                ConfigureGrid(view);
        }
        else if (control is GroupControl group)
        {
            group.Appearance.BackColor = surface;
            group.Appearance.ForeColor = primary;
            group.Appearance.BorderColor = border;
            group.Appearance.Options.UseBackColor = true;
            group.Appearance.Options.UseForeColor = true;
            group.Appearance.Options.UseBorderColor = true;
        }
        else if (control is PanelControl panel)
        {
            panel.Appearance.BackColor = panel.Tag as string == "card"
                ? surface
                : panel.Dock is DockStyle.Top or DockStyle.Bottom
                ? (dark ? Navy800 : White)
                : workspace;
            panel.Appearance.BorderColor = border;
            panel.Appearance.Options.UseBackColor = true;
            panel.Appearance.Options.UseBorderColor = true;
        }
        else if (control is LabelControl label)
        {
            label.Appearance.ForeColor = GetRoleColor(label.Tag as string, primary, secondary);
            label.Appearance.Options.UseForeColor = true;
        }
        else if (control is BaseEdit input)
        {
            ConfigureInput(input);
        }
        else if (control is SimpleButton button)
        {
            ConfigureButton(button, button.Tag as string);
        }
        else if (control is TableLayoutPanel or FlowLayoutPanel)
        {
            control.BackColor = workspace;
        }

        foreach (Control child in control.Controls)
            ApplyThemeToControl(child, workspace, surface, primary, secondary, border, dark);
    }

    public static void ConfigureButton(SimpleButton button, string? role = null)
    {
        string resolvedRole = role ?? button.Tag as string ?? "secondary";
        button.Tag = resolvedRole;
        Color background = resolvedRole switch
        {
            "primary" => Blue600,
            "danger" => Red600,
            "success" => Green600,
            "warning" => Amber600,
            "navigation" => Navy950,
            "navigation-active" => Blue600,
            _ => SurfaceDarkHover
        };
        Color foreground = resolvedRole switch
        {
            "secondary" or "warning" => TextPrimaryDark,
            _ => Color.White
        };
        Color border = resolvedRole == "secondary" ? BorderDark : background;

        button.Appearance.BackColor = background;
        button.Appearance.ForeColor = foreground;
        button.Appearance.BorderColor = border;
        button.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;
    }

    private static string GetTextRole(Color color)
    {
        if (color == Color.White)
            return "inverse";
        if (color == Green600)
            return "success";
        if (color == Amber600)
            return "warning";
        if (color == Red600)
            return "danger";
        if (color == Blue600 || color == Violet600)
            return "accent";
        if (color == Slate500 || color == Slate600 || color == Slate300)
            return "secondary";
        return "primary";
    }

    private static Color GetRoleColor(string? role, Color primary, Color secondary) =>
        role switch
        {
            "secondary" => secondary,
            "accent" => Blue600,
            "success" => Green600,
            "warning" => Amber600,
            "danger" => Red600,
            "inverse" => Color.White,
            _ => primary
        };

    public static void ConfigureGrid(GridView view)
    {
        view.Appearance.HeaderPanel.BackColor = SurfaceDarkElevated;
        view.Appearance.HeaderPanel.ForeColor = TextSecondaryDark;
        view.Appearance.HeaderPanel.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        view.Appearance.HeaderPanel.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.Options.UseForeColor = true;
        view.Appearance.HeaderPanel.Options.UseFont = true;
        view.Appearance.HeaderPanel.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;

        view.Appearance.Row.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        view.Appearance.Row.ForeColor = TextPrimaryDark;
        view.Appearance.Row.BackColor = SurfaceDarkElevated;
        view.Appearance.Row.Options.UseFont = true;
        view.Appearance.Row.Options.UseForeColor = true;
        view.Appearance.Row.Options.UseBackColor = true;

        view.Appearance.EvenRow.BackColor = SurfaceDarkElevated;
        view.Appearance.EvenRow.Options.UseBackColor = true;
        view.Appearance.OddRow.BackColor = IsDark ? Dark.AlternateRow : Light.AlternateRow;
        view.Appearance.OddRow.Options.UseBackColor = true;
        view.Appearance.FocusedRow.BackColor = SelectedDark;
        view.Appearance.FocusedRow.ForeColor = TextPrimaryDark;
        view.Appearance.FocusedRow.Options.UseBackColor = true;
        view.Appearance.FocusedRow.Options.UseForeColor = true;
        view.Appearance.SelectedRow.BackColor = SelectedDark;
        view.Appearance.SelectedRow.ForeColor = TextPrimaryDark;
        view.Appearance.SelectedRow.Options.UseBackColor = true;
        view.Appearance.SelectedRow.Options.UseForeColor = true;

        view.OptionsBehavior.Editable = false;
        view.OptionsBehavior.AutoPopulateColumns = false;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.OptionsSelection.MultiSelect = false;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.RowAutoHeight = true;
        view.RowHeight = 38;
        view.ColumnPanelRowHeight = 42;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsView.EnableAppearanceOddRow = true;
    }
}
