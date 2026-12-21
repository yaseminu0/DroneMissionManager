using DevExpress.XtraSplashScreen;

namespace DroneMissionManager.Forms;

// Açılışta ana pencere hazırlanırken görünen sade ekran.
internal static class SplashScreen
{
    public static void Show()
    {
        FluentSplashScreenOptions options = new()
        {
            Title = "Drone Mission Control",
            Subtitle = "İHA Görev Planlama ve Uçuş Kayıt Yönetimi",
            LeftFooter = $"Sürüm {Application.ProductVersion.Split('+')[0]}",
            RightFooter = "Yükleniyor...",
            LoadingIndicatorType = FluentLoadingIndicatorType.Dots,
            Opacity = 235,
            OpacityColor = Color.FromArgb(13, 27, 48)
        };
        options.AppearanceTitle.Font = AppFonts.Heading(24F);
        options.AppearanceTitle.ForeColor = Color.White;
        options.AppearanceSubtitle.Font = AppFonts.Body(11F);
        options.AppearanceSubtitle.ForeColor = Color.FromArgb(190, 204, 222);
        options.LogoImageOptions.SvgImage = AppIcons.Get(AppIcons.Drone);
        options.LogoImageOptions.SvgImageSize = new Size(64, 64);
        SplashScreenManager.ShowFluentSplashScreen(options, parentForm: null, useFadeIn: true, useFadeOut: true);
    }

    public static void Close(Form main)
    {
        SplashScreenManager.CloseForm(false);
        main.Activate();
    }
}
