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

            Application.Run(new Form1());
        }
    }
}
