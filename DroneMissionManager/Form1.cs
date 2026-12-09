using DevExpress.XtraEditors;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors.Controls;
using DroneMissionManager.Forms;
using DroneMissionManager.Pages;

namespace DroneMissionManager
{
    public partial class Form1 : XtraForm
    {
        private static readonly Color SidebarColor = Color.FromArgb(20, 27, 43);
        private static readonly Color ButtonColor = Color.FromArgb(30, 40, 60);
        private static readonly Color ActiveColor = Color.FromArgb(45, 108, 223);

        // Koleksiyon + generic yapı: her menü başlığı bir ekran üreticisine bağlı.
        private readonly Dictionary<string, Func<Control>> pages;
        private readonly Dictionary<string, SimpleButton> menuButtons = new();

        private readonly PanelControl sidebar = CreatePanel(SidebarColor);
        private readonly PanelControl content = CreatePanel(Color.FromArgb(248, 249, 252));
        private readonly LabelControl pageTitle = new();
        private readonly PanelControl header = CreatePanel(Color.FromArgb(245, 247, 250));
        private readonly SimpleButton themeButton = new() { Text = "Koyu Mod", Dock = DockStyle.Bottom, Height = 43 };
        private bool darkMode;

        public Form1()
        {
            pages = new Dictionary<string, Func<Control>>
            {
                ["Kontrol Paneli"] = () => new DashboardPage(ShowPage),
                ["İHA Yönetimi"] = () => new DroneForm(),
                ["Görev Yönetimi"] = () => new MissionForm(),
                ["Uçuş Kayıtları"] = () => new FlightForm(),
                ["Uçuş Günlükleri"] = () => new FlightLogForm(),
                ["Yapay Zekâ Asistanı"] = () => new AiAssistantForm(),
                ["Raporlar"] = () => new ReportsPage(),
                ["Ayarlar"] = () => new SettingsPage(),
                ["Sistem Hakkında"] = () => new AboutPage()
            };

            InitializeInterface();
            ShowPage("Kontrol Paneli");
        }

        private void InitializeInterface()
        {
            Text = "İHA Görev Yönetim Sistemi";
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1050, 650);

            TableLayoutPanel root = CreateLayout();
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(root);
            root.Controls.Add(sidebar, 0, 0);

            LabelControl logo = new()
            {
                Text = "İHA GÖREV\r\nYÖNETİMİ",
                Location = new Point(20, 25)
            };
            StyleLabel(logo, 15, FontStyle.Bold, Color.White);
            sidebar.Controls.Add(logo);

            TableLayoutPanel mainLayout = CreateLayout();
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 85));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(mainLayout, 1, 0);

            mainLayout.Controls.Add(header, 0, 0);
            mainLayout.Controls.Add(content, 0, 1);

            pageTitle.Location = new Point(25, 12);
            StyleLabel(pageTitle, 18, FontStyle.Bold, ButtonColor);
            header.Controls.Add(pageTitle);

            LabelControl subtitle = new()
            {
                Text = "Yapay Zekâ Destekli İHA Görev Planlama ve Uçuş Kayıt Yönetim Sistemi",
                Location = new Point(27, 52)
            };
            StyleLabel(subtitle, 9, FontStyle.Regular, Color.Gray);
            header.Controls.Add(subtitle);

            themeButton.Click += (sender, e) => ToggleTheme();
            sidebar.Controls.Add(themeButton);

            int y = 105;
            foreach (string title in pages.Keys)
            {
                AddMenuButton(title, y);
                y += 49;
            }
        }

        private void AddMenuButton(string title, int y)
        {
            SimpleButton button = new()
            {
                Text = title,
                Location = new Point(12, y),
                Size = new Size(205, 43),
                Cursor = Cursors.Hand,
                ButtonStyle = BorderStyles.NoBorder
            };
            button.Appearance.Font = new Font("Segoe UI", 10);
            button.Appearance.BackColor = ButtonColor;
            button.Appearance.ForeColor = Color.White;
            button.Appearance.Options.UseFont = true;
            button.Appearance.Options.UseBackColor = true;
            button.Appearance.Options.UseForeColor = true;
            button.Click += (sender, e) => ShowPage(title);

            menuButtons[title] = button;
            sidebar.Controls.Add(button);
        }

        private void ShowPage(string title)
        {
            try
            {
                Control view = pages[title]();
                ClearContent();

                // Alt formlar panel içine gömülür.
                if (view is Form form)
                {
                    form.TopLevel = false;
                    form.FormBorderStyle = FormBorderStyle.None;
                }

                view.Dock = DockStyle.Fill;
                content.Controls.Add(view);
                view.Show();

                pageTitle.Text = title;
                foreach (var (name, button) in menuButtons)
                    button.Appearance.BackColor = name == title ? ActiveColor : ButtonColor;
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
        }

        // Açık / koyu görünüm arasında geçiş yapar (DevExpress WXI teması).
        private void ToggleTheme()
        {
            darkMode = !darkMode;
            UserLookAndFeel.Default.SetSkinStyle("WXI", darkMode ? "Darkness" : "Default");

            header.Appearance.BackColor = darkMode ? Color.FromArgb(32, 38, 52) : Color.FromArgb(245, 247, 250);
            content.Appearance.BackColor = darkMode ? Color.FromArgb(24, 29, 41) : Color.FromArgb(248, 249, 252);
            pageTitle.Appearance.ForeColor = darkMode ? Color.White : ButtonColor;
            themeButton.Text = darkMode ? "Açık Mod" : "Koyu Mod";
        }

        private void ClearContent()
        {
            while (content.Controls.Count > 0)
            {
                Control control = content.Controls[0];
                content.Controls.RemoveAt(0);
                control.Dispose();
            }
        }

        private static TableLayoutPanel CreateLayout() => new()
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        private static PanelControl CreatePanel(Color color)
        {
            PanelControl panel = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
            panel.Appearance.BackColor = color;
            panel.Appearance.Options.UseBackColor = true;
            return panel;
        }

        private static void StyleLabel(LabelControl label, float size, FontStyle style, Color color)
        {
            label.Appearance.Font = new Font("Segoe UI", size, style);
            label.Appearance.ForeColor = color;
            label.Appearance.Options.UseFont = true;
            label.Appearance.Options.UseForeColor = true;
        }

        // Form1.Designer.cs içinde kayıtlı olay için gereklidir.
        private void Form1_Load(object? sender, EventArgs e)
        {
        }
    }
}
