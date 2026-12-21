using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.Utils;
using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;

namespace DroneMissionManager.Forms;

// Uygulamanın lacivert paletini DevExpress WXI temasına ekler. Böylece Ribbon,
// Accordion ve Grid aynı renkleri temadan alır; tek tek boyamak gerekmez.
internal static class AppSkin
{
    private const string SkinName = "WXI";
    private const string DarkPalette = "Mission Control Dark";
    private const string LightPalette = "Mission Control Light";
    private static bool registered;

    public static void Apply(bool dark)
    {
        if (!registered)
        {
            SkinManager.EnableFormSkins();   // pencere başlıkları da temayı kullanır
            WindowsFormsSettings.DefaultFont = AppFonts.Body(9F);
            // Renkleri Windows ayarları değil, uygulamanın kendi teması belirler.
            WindowsFormsSettings.TrackWindowsAppMode = DefaultBoolean.False;
            WindowsFormsSettings.TrackWindowsAccentColor = DefaultBoolean.False;
            Register(DarkPalette, basePalette: "Darkness", dark: true);
            Register(LightPalette, basePalette: null, dark: false);
            registered = true;
        }

        UiTheme.SetDarkMode(dark);
        UserLookAndFeel.Default.SetSkinStyle(SkinName, dark ? DarkPalette : LightPalette);
    }

    // Hazır paletin tüm renkleri alınır, yalnızca uygulamaya ait olanlar değiştirilir.
    private static void Register(string name, string? basePalette, bool dark)
    {
        if (basePalette == null) UserLookAndFeel.Default.SetSkinStyle(SkinName);
        else UserLookAndFeel.Default.SetSkinStyle(SkinName, basePalette);

        Skin skin = CommonSkins.GetSkin(UserLookAndFeel.Default);
        SvgPalette source = skin.SvgPalettes["DefaultSkinPalette"];
        source = source.CustomPalette ?? source;

        UiTheme.SetDarkMode(dark);
        Dictionary<string, Color> overrides = Overrides();
        SvgPalette palette = new();
        foreach (SvgColor color in source.Colors)
            palette.Colors.Add(overrides.TryGetValue(color.Name, out Color value)
                ? new SvgColor(color.Name, value)
                : color.Clone());

        skin.CustomSvgPalettes.Add(new SvgPaletteKey(skin.CustomSvgPalettes.Count, name), palette);
    }

    private static Dictionary<string, Color> Overrides() => new()
    {
        ["Background 200"] = UiTheme.SurfaceDark,
        ["Background 100"] = UiTheme.Navy800,
        ["Background 0"] = UiTheme.Workspace,
        ["Background -100"] = UiTheme.SurfaceDarkHover,
        ["Background -200"] = UiTheme.BorderDark,
        ["Foreground 100"] = UiTheme.TextPrimaryDark,
        ["Foreground 50"] = UiTheme.TextSecondaryDark,
        ["Foreground 25"] = Muted(),
        ["Edit Background 0"] = UiTheme.SurfaceDarkElevated,
        ["Edit Background -50"] = UiTheme.SurfaceDarkHover,
        ["Edit Background -100"] = UiTheme.SurfaceDarkHover,
        ["Edit Background -200"] = UiTheme.BorderDark,
        ["Edit Background -300"] = UiTheme.BorderDark,
        ["Edit Foreground 100"] = UiTheme.TextPrimaryDark,
        ["Edit Foreground 50"] = UiTheme.TextSecondaryDark,
        ["Edit Foreground 25"] = Muted(),
        ["Line 100"] = Muted(),
        ["Line 50"] = UiTheme.BorderDark,
        ["Line 25"] = UiTheme.BorderDark,
        // Ribbon penceresinin başlık çubuğu.
        ["Secondary Background 0"] = UiTheme.Workspace,
        ["Secondary Background -100"] = UiTheme.SurfaceDarkHover,
        ["Secondary Background -200"] = UiTheme.BorderDark,
        ["Secondary Foreground 100"] = UiTheme.TextPrimaryDark,
        ["Secondary Foreground 25"] = Muted(),
        ["Primary Background 100"] = UiTheme.Blue600,
        ["Primary Background 0"] = UiTheme.Blue600,
        ["Primary Background -100"] = UiTheme.Blue700,
        ["Primary Background -200"] = UiTheme.Blue700,
        ["Primary Foreground 100"] = Color.White,
        ["Primary Foreground 25"] = Muted(),

        // Simgelerin renkleri; siyah çizgiler koyu temada açık renge döner.
        ["Red"] = UiTheme.Red600,
        ["Green"] = UiTheme.Green600,
        ["Blue"] = UiTheme.Blue600,
        ["Yellow"] = UiTheme.Amber600,
        ["Black"] = UiTheme.TextPrimaryDark,
        ["Gray"] = UiTheme.TextSecondaryDark,
        ["White"] = UiTheme.SurfaceDark
    };

    // Devre dışı yazılar ve belirgin çizgiler: ikincil metin ile zemin arası.
    private static Color Muted()
    {
        Color text = UiTheme.TextSecondaryDark, back = UiTheme.SurfaceDark;
        return Color.FromArgb((text.R + back.R) / 2, (text.G + back.G) / 2, (text.B + back.B) / 2);
    }
}
