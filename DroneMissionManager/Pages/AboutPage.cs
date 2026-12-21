using DevExpress.XtraEditors;
using DroneMissionManager.Forms;

namespace DroneMissionManager.Pages
{
    public sealed class AboutPage : PageBase, IThemeAware
    {
        private const string Styles = """
            .hero { display: flex; flex-direction: row; align-items: center; padding: 26px 30px; border-radius: 12px; background-color: %raised%; border: 1px solid %border%; }
            .product { font-weight: bold; font-size: 26px; color: %text%; }
            .columns { display: flex; flex-direction: row; margin-top: 14px; }
            .box { flex-grow: 1; flex-basis: 0px; padding: 18px 22px; margin-right: 14px; border-radius: 12px; background-color: %raised%; border: 1px solid %border%; display: flex; flex-direction: column; }
            .last { margin-right: 0px; }
            """;

        public AboutPage()
        {
            Padding = new Padding(16, 10, 16, 12);
            DevExpress.Utils.SvgImageCollection images = new();
            images.Add("drone", AppIcons.Get(AppIcons.DroneImage));
            HtmlView view = new() { HtmlImages = images };
            view.Show(Build, Styles);
            Controls.Add(new CardPanel("", view));
            Disposed += (sender, e) => images.Dispose();
        }

        void IThemeAware.ApplyTheme(bool dark) => BackColor = UiTheme.Workspace;

        private static string Build() =>
            "<div class='page'><div class='hero'><img src='drone' width='240' height='135'>" +
            "<div style='margin-left: 28px;'><div class='product'>Drone Mission Control</div>" +
            "<div class='title' style='margin-top: 6px;'>Yapay Zekâ Destekli İHA Görev Planlama ve Uçuş Kayıt Yönetimi</div>" +
            $"<div class='muted' style='margin-top: 10px;'>Sürüm {Html.Text(Application.ProductVersion.Split('+')[0])} · Ders: Nesne Tabanlı Programlama</div>" +
            "</div></div><div class='columns'>" +
            "<div class='box'><div class='title' style='margin-bottom: 8px;'>Kapsam</div><div>" +
            Html.Field("Yönetir", "İHA, görev, uçuş ve günlük kayıtları") +
            Html.Field("Raporlar", "PDF, Excel ve CSV çıktısı") +
            Html.Field("Yapmaz", "Gerçek hava aracı kontrolü, simülasyon, canlı takip") + "</div></div>" +
            "<div class='box last'><div class='title' style='margin-bottom: 8px;'>Teknoloji</div><div>" +
            Html.Field("Uygulama", "C# / .NET 10 / Windows Forms") +
            Html.Field("Arayüz", "DevExpress 26.1") +
            Html.Field("Veri", "PostgreSQL 16 / EF Core / Npgsql") +
            Html.Field("Yapay zekâ", "Ollama / Qwen 2.5 3B") +
            Html.Field("Harita verisi", "Natural Earth") + "</div></div></div></div>";
    }
}
