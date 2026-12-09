using DevExpress.XtraEditors;

namespace DroneMissionManager.Pages
{
    // Tüm bilgi sayfalarının ortak görünümü (kalıtım).
    public abstract class PageBase : XtraUserControl
    {
        protected PageBase()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(30);
            AutoScroll = true;
        }

        protected void AddHeading(string text) => AddText(text, 18, FontStyle.Bold);

        protected void AddParagraph(string text) => AddText(text, 11, FontStyle.Regular);

        protected void AddBlock(Control control)
        {
            control.Dock = DockStyle.Top;
            Controls.Add(control);
            control.BringToFront(); // Eklenme sırasıyla yukarıdan aşağı dizilir.
        }

        private void AddText(string text, float size, FontStyle style)
        {
            LabelControl label = new()
            {
                AutoSizeMode = LabelAutoSizeMode.Vertical,
                Text = text,
                Padding = new Padding(0, 0, 0, 12)
            };
            label.Appearance.Font = new Font("Segoe UI", size, style);
            label.Appearance.Options.UseFont = true;
            label.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            label.Appearance.Options.UseTextOptions = true;
            AddBlock(label);
        }
    }
}
