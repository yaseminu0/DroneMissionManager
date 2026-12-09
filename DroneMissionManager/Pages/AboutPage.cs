namespace DroneMissionManager.Pages
{
    public sealed class AboutPage : PageBase
    {
        public AboutPage()
        {
            AddHeading("Yapay Zekâ Destekli İHA Görev Planlama ve Uçuş Kayıt Yönetim Sistemi");
            AddParagraph($"Sürüm: {Application.ProductVersion.Split('+')[0]}");
            AddParagraph(
                "İHA envanteri, görevler, uçuş kayıtları ve uçuş günlükleri için geliştirilmiş " +
                "bir masaüstü yönetim uygulamasıdır. Gerçek hava araçlarını kontrol etmez ve " +
                "uçuş simülasyonu yapmaz.");
            AddParagraph(
                "Teknolojiler: C#, .NET 10, Windows Forms, DevExpress, PostgreSQL 16, " +
                "Entity Framework Core, Npgsql, Ollama (Qwen 2.5 3B)");
            AddParagraph("Ders: Nesne Tabanlı Programlama");
        }
    }
}
