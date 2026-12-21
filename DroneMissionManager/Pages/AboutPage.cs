using DevExpress.XtraEditors;
using DroneMissionManager.Forms;

namespace DroneMissionManager.Pages
{
    public sealed class AboutPage : PageBase
    {
        public AboutPage()
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = UiTheme.Navy900,
                Padding = new Padding(0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            PanelControl identity = CreateCard();
            LabelControl title = new()
            {
                Text = "Yapay Zekâ Destekli İHA\nGörev Planlama ve Uçuş Kayıt Yönetimi",
                Location = new Point(22, 14),
                AutoSizeMode = LabelAutoSizeMode.None,
                Size = new Size(760, 76)
            };
            UiTheme.ConfigureLabel(title, 17F, FontStyle.Bold, UiTheme.TextPrimaryDark);
            LabelControl description = new()
            {
                Text = "İHA envanteri, görevler, uçuş kayıtları ve uçuş günlükleri için masaüstü operasyon yönetimi.",
                Location = new Point(24, 104),
                AutoSizeMode = LabelAutoSizeMode.None,
                Size = new Size(760, 38)
            };
            UiTheme.ConfigureLabel(description, 9.5F, FontStyle.Regular, UiTheme.TextSecondaryDark);
            identity.Controls.Add(title);
            identity.Controls.Add(description);

            PanelControl version = CreateCard();
            LabelControl versionTitle = new() { Text = "Uygulama", Location = new Point(18, 18), AutoSizeMode = LabelAutoSizeMode.None, Size = new Size(180, 22) };
            UiTheme.ConfigureLabel(versionTitle, 9F, FontStyle.Bold, UiTheme.TextSecondaryDark);
            LabelControl versionValue = new()
            {
                Text = $"Sürüm {Application.ProductVersion.Split('+')[0]}",
                Location = new Point(18, 48),
                AutoSizeMode = LabelAutoSizeMode.None,
                Size = new Size(220, 30)
            };
            UiTheme.ConfigureLabel(versionValue, 16F, FontStyle.Bold, UiTheme.TextPrimaryDark);
            version.Controls.Add(versionTitle);
            version.Controls.Add(versionValue);

            PanelControl scope = CreateCard();
            LabelControl scopeTitle = new() { Text = "Uygulama Kapsamı", Location = new Point(20, 18), AutoSizeMode = LabelAutoSizeMode.None, Size = new Size(240, 24) };
            UiTheme.ConfigureLabel(scopeTitle, 10F, FontStyle.Bold, UiTheme.TextPrimaryDark);
            LabelControl scopeText = new()
            {
                Text = "İHA envanterini, görevleri, uçuş kayıtlarını ve uçuş günlüklerini yönetir.\nGerçek hava aracını kontrol etmez veya uçuş simülasyonu yapmaz.",
                Location = new Point(20, 52),
                AutoSizeMode = LabelAutoSizeMode.None,
                Size = new Size(620, 72)
            };
            UiTheme.ConfigureLabel(scopeText, 9.5F, FontStyle.Regular, UiTheme.TextSecondaryDark);
            scope.Controls.Add(scopeTitle);
            scope.Controls.Add(scopeText);

            PanelControl technology = CreateCard();
            LabelControl technologyTitle = new() { Text = "Teknoloji Yığını", Location = new Point(18, 18), AutoSizeMode = LabelAutoSizeMode.None, Size = new Size(220, 24) };
            UiTheme.ConfigureLabel(technologyTitle, 10F, FontStyle.Bold, UiTheme.TextPrimaryDark);
            LabelControl technologyText = new()
            {
                Text = "C# / .NET 10\nWindows Forms / DevExpress\nPostgreSQL 16 / EF Core\nNpgsql / Ollama (Qwen 2.5 3B)\nDers: Nesne Tabanlı Programlama",
                Location = new Point(18, 52),
                AutoSizeMode = LabelAutoSizeMode.None,
                Size = new Size(260, 170)
            };
            UiTheme.ConfigureLabel(technologyText, 9.5F, FontStyle.Regular, UiTheme.TextSecondaryDark);
            technology.Controls.Add(technologyTitle);
            technology.Controls.Add(technologyText);

            layout.Controls.Add(identity, 0, 0);
            layout.Controls.Add(version, 1, 0);
            layout.Controls.Add(scope, 0, 1);
            layout.Controls.Add(technology, 1, 1);
            Controls.Add(layout);
        }

        private static PanelControl CreateCard()
        {
            PanelControl card = new()
            {
                Dock = DockStyle.Fill,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple,
                Margin = new Padding(6)
            };
            card.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
            card.Appearance.BorderColor = UiTheme.BorderDark;
            card.Appearance.Options.UseBackColor = true;
            card.Appearance.Options.UseBorderColor = true;
            return card;
        }
    }
}
