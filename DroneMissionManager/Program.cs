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
            Application.ThreadException += (sender, e) =>
            {
                Services.AppLog.Error(e.Exception, "Yakalanmayan arayüz hatası");
                Forms.UiKit.ShowError(e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
            {
                if (e.ExceptionObject is Exception exception)
                    Services.AppLog.Error(exception, "Yakalanmayan hata");
            };
            TaskScheduler.UnobservedTaskException += (sender, e) =>
            {
                Services.AppLog.Error(e.Exception, "Gözlenmeyen görev hatası");
                e.SetObserved();
            };

            // Tema pencereden önce hazırlanır; başlık çubuğu ilk açılışta doğru renktedir.
            Forms.AppSkin.Apply(Forms.UserPreferences.LoadDarkMode());

            // Açılış sırası: açılış ekranı (gerçek denetimler) → giriş → Kontrol Paneli.
            // Kullanıcı oturumu kapatırsa yalnızca giriş ekranı yeniden açılır.
            bool adminCreated;
            string? initialPassword;
            using (Forms.StartupForm startup = new())
            {
                startup.ShowDialog();
                adminCreated = startup.AdminCreated;
                initialPassword = startup.InitialPassword;
            }

            while (true)
            {
                using (Forms.LoginForm login = new(adminCreated, initialPassword))
                {
                    if (login.ShowDialog() != DialogResult.OK)
                        return;
                }
                adminCreated = false;
                initialPassword = null;

                // Varsayılan ya da yönetici tarafından verilen parolayla giren kullanıcı, kendi
                // parolasını belirlemeden ana pencereye geçemez. Vazgeçerse giriş ekranına döner.
                if (Security.UserSession.MustChangePassword)
                {
                    using Forms.ChangePasswordDialog change = new(mandatory: true);
                    if (change.ShowDialog() != DialogResult.OK)
                    {
                        Services.AuditService.Write("SignOut", "User", Security.UserSession.Current?.Id, "Zorunlu parola değişikliği yapılmadı; oturum kapatıldı");
                        Security.UserSession.End();
                        continue;
                    }
                }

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
