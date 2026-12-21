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
        Color AlternateRow,
        Color Cyan,
        Color Icon);

    private static readonly Palette Light = new(
        ColorTranslator.FromHtml("#0D1B30"),
        ColorTranslator.FromHtml("#EDF1F6"),
        ColorTranslator.FromHtml("#FFFFFF"),
        ColorTranslator.FromHtml("#FFFFFF"),
        ColorTranslator.FromHtml("#FFFFFF"),
        ColorTranslator.FromHtml("#E6EDF6"),
        ColorTranslator.FromHtml("#D0D9E4"),
        ColorTranslator.FromHtml("#10233F"),
        ColorTranslator.FromHtml("#586A82"),
        ColorTranslator.FromHtml("#1F5FB4"),
        ColorTranslator.FromHtml("#17498C"),
        ColorTranslator.FromHtml("#E3EDF9"),
        ColorTranslator.FromHtml("#11805F"),
        ColorTranslator.FromHtml("#DFF3EC"),
        ColorTranslator.FromHtml("#B4690E"),
        ColorTranslator.FromHtml("#FDF0DD"),
        ColorTranslator.FromHtml("#C43D3D"),
        ColorTranslator.FromHtml("#FBE7E7"),
        ColorTranslator.FromHtml("#6B4FC0"),
        ColorTranslator.FromHtml("#DCE8F7"),
        ColorTranslator.FromHtml("#F7F9FC"),
        ColorTranslator.FromHtml("#0B7FA0"),
        ColorTranslator.FromHtml("#3A5578"));

    private static readonly Palette Dark = new(
        ColorTranslator.FromHtml("#0A1424"),
        ColorTranslator.FromHtml("#0A1322"),
        ColorTranslator.FromHtml("#0E1A2D"),
        ColorTranslator.FromHtml("#121F35"),
        ColorTranslator.FromHtml("#15253E"),
        ColorTranslator.FromHtml("#1D3150"),
        ColorTranslator.FromHtml("#273B59"),
        ColorTranslator.FromHtml("#EEF3FA"),
        ColorTranslator.FromHtml("#A3B3C8"),
        ColorTranslator.FromHtml("#4C8DF0"),
        ColorTranslator.FromHtml("#76A9F5"),
        ColorTranslator.FromHtml("#1A3356"),
        ColorTranslator.FromHtml("#3DB88F"),
        ColorTranslator.FromHtml("#153C36"),
        ColorTranslator.FromHtml("#EBAA4C"),
        ColorTranslator.FromHtml("#42331F"),
        ColorTranslator.FromHtml("#F07272"),
        ColorTranslator.FromHtml("#45252F"),
        ColorTranslator.FromHtml("#A78BFA"),
        ColorTranslator.FromHtml("#1E4274"),
        ColorTranslator.FromHtml("#13223A"),
        ColorTranslator.FromHtml("#2EC4E6"),
        ColorTranslator.FromHtml("#AFC2D9"));

    private static Palette current = Light;

    // Ayarlar sayfasındaki tema önizlemesi için, o an etkin olmayan temanın renkleri de okunur.
    public static (Color Sidebar, Color Workspace, Color Header, Color Card, Color Border, Color Text, Color Muted, Color Accent, Color Cyan)
        PreviewOf(bool dark)
    {
        Palette p = dark ? Dark : Light;
        return (p.Sidebar, p.Workspace, p.Header, p.Card, p.Border, p.TextPrimary, p.TextSecondary, p.Accent, p.Cyan);
    }

    public static bool IsDark { get; private set; }
    public static Font FamilyRegular { get; } = AppFonts.Body(10F);
    public static Font FamilyMedium { get; } = AppFonts.Body(10F, FontStyle.Bold);
    public static Font FamilyTitle { get; } = AppFonts.Heading(22F);
    public static Font FamilySection { get; } = AppFonts.Heading(14F);
    public static Font FamilyCardValue { get; } = AppFonts.Heading(26F);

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
    public static Color Cyan => current.Cyan;
    public static Color IconColor => current.Icon;

    // Ana düğmelerin elektrik mavisinden camgöbeğine renk geçişi. Beyaz yazı iki
    // uçta da okunur.
    public static Color GradientStart => ColorTranslator.FromHtml("#2563EB");
    public static Color GradientEnd => ColorTranslator.FromHtml("#0B7A9C");

    public static void SetDarkMode(bool dark)
    {
        IsDark = dark;
        current = dark ? Dark : Light;
    }

    public static void ConfigureLabel(LabelControl label, float size, FontStyle style, Color color)
    {
        // Büyük ve kalın yazılar başlıktır.
        label.Appearance.Font = size >= 12F && style == FontStyle.Bold
            ? AppFonts.Heading(size)
            : AppFonts.Body(size, style);
        label.Appearance.ForeColor = color;
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        label.Tag ??= GetTextRole(color);
    }

    public static void ConfigureInput(BaseEdit input)
    {
        input.BackColor = SurfaceDarkElevated;
        input.ForeColor = TextPrimaryDark;
        input.Font = AppFonts.Body(9.5F, FontStyle.Regular);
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
            foreach (GridView view in grid.ViewCollection.OfType<GridView>())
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
            control.BackColor = IsInsideCard(control) ? SurfaceDark : workspace;
        }

        foreach (Control child in control.Controls)
            ApplyThemeToControl(child, workspace, surface, primary, secondary, border, dark);
    }

    private static bool IsInsideCard(Control control)
    {
        for (Control? parent = control.Parent; parent != null; parent = parent.Parent)
        {
            if (parent is CardPanel)
                return true;
        }
        return false;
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
            "secondary" => TextPrimaryDark,
            "warning" => IsDark ? Workspace : Color.White,
            _ => Color.White
        };
        Color border = resolvedRole == "secondary" ? BorderDark : background;

        button.Appearance.BackColor = background;
        button.Appearance.ForeColor = foreground;
        button.Appearance.BorderColor = border;
        button.Appearance.Font = AppFonts.Body(9.5F, FontStyle.Bold);
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;

        // Kullanılamayan düğme rengini yitirir; tıklanabilir gibi görünmez.
        button.AppearanceDisabled.BackColor = Workspace;
        button.AppearanceDisabled.ForeColor = TextSecondaryDark;
        button.AppearanceDisabled.BorderColor = BorderDark;
        button.AppearanceDisabled.Options.UseBackColor = true;
        button.AppearanceDisabled.Options.UseForeColor = true;
        button.AppearanceDisabled.Options.UseBorderColor = true;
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
        view.Appearance.HeaderPanel.Font = AppFonts.Body(9.5F, FontStyle.Bold);
        view.Appearance.HeaderPanel.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.Options.UseForeColor = true;
        view.Appearance.HeaderPanel.Options.UseFont = true;
        view.Appearance.HeaderPanel.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;

        view.Appearance.Row.Font = AppFonts.Body(9.5F, FontStyle.Regular);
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
        view.Appearance.HideSelectionRow.BackColor = SelectedDark;
        view.Appearance.HideSelectionRow.ForeColor = TextPrimaryDark;
        view.Appearance.HideSelectionRow.Options.UseBackColor = true;
        view.Appearance.HideSelectionRow.Options.UseForeColor = true;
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
        view.OptionsView.ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False;
        view.FocusRectStyle = DrawFocusRectStyle.None;
        view.Appearance.HorzLine.BackColor = BorderDark;
        view.Appearance.HorzLine.Options.UseBackColor = true;
        view.OptionsView.RowAutoHeight = false;
        view.RowHeight = 38;
        view.ColumnPanelRowHeight = 42;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsView.EnableAppearanceOddRow = true;
        view.OptionsFilter.AllowAutoFilterConditionChange = DevExpress.Utils.DefaultBoolean.False;
        // Fareyle üzerine gelinen satır hafifçe vurgulanır.
        view.OptionsSelection.EnableAppearanceHotTrackedRow = DevExpress.Utils.DefaultBoolean.True;
        view.Appearance.HotTrackedRow.BackColor = SurfaceDarkHover;
        view.Appearance.HotTrackedRow.Options.UseBackColor = true;
        AttachEmptyState(view);
    }

    // Boş tabloda düz beyaz alan yerine kısa bir açıklama gösterilir.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GridView, System.Runtime.CompilerServices.StrongBox<string>> EmptyStates = new();
    private const string DefaultEmptyDetail = "Yeni Kayıt komutuyla ilk kaydı ekleyebilirsiniz.";

    // Kayıt eklenemeyen tablolar (ör. oturum günlüğü) kendi açıklamasını verir.
    public static void SetEmptyDetail(GridView view, string detail)
    {
        AttachEmptyState(view);
        if (EmptyStates.TryGetValue(view, out var box))
            box.Value = detail;
    }

    public static void AttachEmptyState(GridView view)
    {
        if (EmptyStates.TryGetValue(view, out _))
            return;
        var text = new System.Runtime.CompilerServices.StrongBox<string>(DefaultEmptyDetail);
        EmptyStates.Add(view, text);
        view.CustomDrawEmptyForeground += (sender, e) =>
        {
            if (view.RowCount > 0)
                return;
            bool filtered = !string.IsNullOrEmpty(view.FindFilterText) || !string.IsNullOrEmpty(view.ActiveFilterString);
            string title = filtered ? "Eşleşen kayıt yok" : "Henüz kayıt yok";
            string detail = filtered ? "Arama veya filtre ölçütlerini değiştirin." : text.Value ?? DefaultEmptyDetail;
            Rectangle area = e.Bounds;
            int icon = UiKit.Scale(30), top = area.Top + Math.Max(UiKit.Scale(14), (area.Height - UiKit.Scale(84)) / 2);
            using (Image image = DevExpress.Utils.Svg.SvgBitmap.Create(AppIcons.Get(filtered ? AppIcons.Search : AppIcons.Table, TextSecondaryDark))
                       .Render(new Size(icon, icon), null, DevExpress.Utils.DefaultBoolean.True, DevExpress.Utils.DefaultBoolean.False))
                e.Graphics.DrawImage(image, area.Left + (area.Width - icon) / 2, top, icon, icon);
            TextRenderer.DrawText(e.Graphics, title, AppFonts.Body(10F, FontStyle.Bold),
                new Rectangle(area.Left, top + icon + UiKit.Scale(8), area.Width, UiKit.Scale(20)), TextPrimaryDark,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            if (view.GridControl.Height > UiKit.Scale(150))
                TextRenderer.DrawText(e.Graphics, detail, AppFonts.Body(9F),
                    new Rectangle(area.Left, top + icon + UiKit.Scale(30), area.Width, UiKit.Scale(18)), TextSecondaryDark,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            e.Handled = true;
        };
    }
}
