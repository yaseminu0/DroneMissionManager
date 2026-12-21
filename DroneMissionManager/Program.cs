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

            // Açılış sırası: açılış ekranı (gerçek denetimler) → giriş → Kontrol Paneli.
            // Kullanıcı oturumu kapatırsa yalnızca giriş ekranı yeniden açılır.
            bool adminCreated;
            using (Forms.StartupForm startup = new())
            {
                startup.ShowDialog();
                adminCreated = startup.AdminCreated;
            }

            while (true)
            {
                using (Forms.LoginForm login = new(adminCreated))
                {
                    if (login.ShowDialog() != DialogResult.OK)
                        return;
                }
                adminCreated = false;

                Form1 main = new();
                Application.Run(main);
                bool signedOut = main.SignedOut;
                Security.UserSession.End();
                if (!signedOut)
                    return;
            }
        }
    }
}
