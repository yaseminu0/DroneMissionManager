using System.Globalization;
using DroneMissionManager.Localization;

namespace DroneMissionManager
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            // Tarih, sayı ve DevExpress metinleri Türkçe görünsün.
            CultureInfo turkish = CultureInfo.GetCultureInfo("tr-TR");
            CultureInfo.DefaultThreadCurrentCulture = turkish;
            CultureInfo.DefaultThreadCurrentUICulture = turkish;
            Thread.CurrentThread.CurrentCulture = turkish;
            Thread.CurrentThread.CurrentUICulture = turkish;
            TurkishLocalization.Apply();

            // Yakalanmayan hatalar uygulamayı kapatmasın.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (sender, e) => Forms.UiKit.ShowError(e.Exception);

            // Tema pencereden önce hazırlanır; başlık çubuğu ilk açılışta doğru renktedir.
            Forms.AppSkin.Apply(Forms.UserPreferences.LoadDarkMode());

            // Giriş → ana pencere. Kullanıcı oturumu kapatırsa giriş ekranı yeniden açılır.
            while (true)
            {
                using (Forms.LoginForm login = new())
                {
                    if (login.ShowDialog() != DialogResult.OK)
                        return;
                }

                Forms.SplashScreen.Show();
                Form1 main = new();
                main.Shown += (sender, e) => Forms.SplashScreen.Close(main);
                Application.Run(main);
                bool signedOut = main.SignedOut;
                Security.UserSession.End();
                if (!signedOut)
                    return;
            }
        }
    }
}
