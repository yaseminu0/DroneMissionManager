using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DroneMissionManager.Forms;
using DroneMissionManager.Pages;

namespace DroneMissionManager
{
    public partial class Form1 : XtraForm
    {
        private readonly Dictionary<string, Func<Control>> pages;
        private readonly Dictionary<string, SimpleButton> menuButtons = new();
        private readonly Dictionary<string, string> pageDescriptions = new()
        {
            ["Kontrol Paneli"] = "Operasyonel durumun genel görünümü",
            ["İHA Yönetimi"] = "İHA envanteri, batarya ve durum yönetimi",
            ["Görev Yönetimi"] = "Görev planlama ve İHA atama işlemleri",
            ["Uçuş Kayıtları"] = "Kalkış, iniş ve uçuş süresi kayıtları",
            ["Uçuş Günlükleri"] = "Uçuşlara ait olay ve sistem kayıtları",
            ["Yapay Zekâ Asistanı"] = "Veri destekli operasyonel analiz",
            ["Raporlar"] = "Envanter, görev ve uçuş raporları",
            ["Ayarlar"] = "Sistem bileşenlerinin çalışma durumu",
            ["Sistem Hakkında"] = "Uygulama sürümü ve ürün bilgileri"
        };
        private readonly Dictionary<string, string> menuIcons = new()
        {
            ["Kontrol Paneli"] = "\uE80F",
            ["İHA Yönetimi"] = "\uE7F4",
            ["Görev Yönetimi"] = "\uE8A1",
            ["Uçuş Kayıtları"] = "\uE81C",
            ["Uçuş Günlükleri"] = "\uE8F2",
            ["Yapay Zekâ Asistanı"] = "\uE99A",
            ["Raporlar"] = "\uE9D9",
            ["Ayarlar"] = "\uE713",
            ["Sistem Hakkında"] = "\uE946"
        };

        private readonly PanelControl sidebar = CreatePanel(UiTheme.Navy950);
        private readonly PanelControl content = CreatePanel(UiTheme.Navy900);
        private readonly PanelControl header = CreatePanel(UiTheme.Navy800);
        private readonly FlowLayoutPanel navigationPanel = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(10, 12, 10, 8),
            BackColor = UiTheme.Navy950,
            Margin = Padding.Empty
        };
        private readonly LabelControl pageTitle = new();
        private readonly LabelControl pageSubtitle = new();
        private readonly LabelControl sessionLabel = new();
        private readonly SimpleButton themeButton = new()
        {
            Text = "Açık Mod",
            Size = new Size(114, 38),
            Margin = new Padding(8, 0, 0, 0)
        };
        private bool darkMode = true;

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

            UiTheme.SetDarkMode(darkMode);
            InitializeInterface();
            UserLookAndFeel.Default.SetSkinStyle("WXI", "Darkness");
            ShowPage("Kontrol Paneli");
        }

        private void InitializeInterface()
        {
            Text = "Drone Mission Control";
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1050, 650);
            BackColor = UiTheme.Workspace;

            TableLayoutPanel root = CreateLayout();
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 254));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(root);
            root.Controls.Add(sidebar, 0, 0);

            TableLayoutPanel sidebarLayout = CreateLayout();
            sidebarLayout.ColumnCount = 1;
            sidebarLayout.RowCount = 2;
            sidebarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
            sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            sidebar.Controls.Add(sidebarLayout);
            sidebarLayout.Controls.Add(CreateBrand(), 0, 0);
            sidebarLayout.Controls.Add(navigationPanel, 0, 1);

            TableLayoutPanel mainLayout = CreateLayout();
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(mainLayout, 1, 0);
            mainLayout.Controls.Add(header, 0, 0);
            mainLayout.Controls.Add(content, 0, 1);

            TableLayoutPanel headerLayout = CreateLayout();
            headerLayout.ColumnCount = 2;
            headerLayout.RowCount = 1;
            headerLayout.Padding = new Padding(28, 8, 24, 8);
            headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            header.Controls.Add(headerLayout);

            TableLayoutPanel titleLayout = CreateLayout();
            titleLayout.ColumnCount = 1;
            titleLayout.RowCount = 2;
            titleLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
            titleLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
            pageTitle.Dock = DockStyle.Fill;
            pageTitle.AutoSizeMode = LabelAutoSizeMode.None;
            UiTheme.ConfigureLabel(pageTitle, 20F, FontStyle.Bold, UiTheme.TextPrimaryDark);
            pageSubtitle.Dock = DockStyle.Fill;
            pageSubtitle.AutoSizeMode = LabelAutoSizeMode.None;
            UiTheme.ConfigureLabel(pageSubtitle, 9F, FontStyle.Regular, UiTheme.TextSecondaryDark);
            titleLayout.Controls.Add(pageTitle, 0, 0);
            titleLayout.Controls.Add(pageSubtitle, 0, 1);
            headerLayout.Controls.Add(titleLayout, 0, 0);

            FlowLayoutPanel headerActions = new()
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 10, 0, 0),
                Margin = Padding.Empty
            };
            sessionLabel.Text = "KONTROL MERKEZİ";
            sessionLabel.AutoSizeMode = LabelAutoSizeMode.None;
            sessionLabel.Size = new Size(140, 34);
            sessionLabel.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            sessionLabel.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            sessionLabel.Appearance.Options.UseTextOptions = true;
            UiTheme.ConfigureLabel(sessionLabel, 8.5F, FontStyle.Bold, UiTheme.Blue600);
            headerActions.Controls.Add(themeButton);
            headerActions.Controls.Add(sessionLabel);
            headerLayout.Controls.Add(headerActions, 1, 0);

            themeButton.Click += (sender, e) => ToggleTheme();
            themeButton.ButtonStyle = BorderStyles.Simple;
            themeButton.Tag = "secondary";
            UiTheme.ConfigureButton(themeButton);

            foreach (string title in pages.Keys)
                AddMenuButton(title);

            ApplyShellTheme();
        }

        private PanelControl CreateBrand()
        {
            PanelControl brand = new()
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyles.NoBorder
            };
            brand.Appearance.BackColor = UiTheme.Navy950;
            brand.Appearance.Options.UseBackColor = true;

            PanelControl brandMark = new()
            {
                Location = new Point(18, 22),
                Size = new Size(42, 42),
                BorderStyle = BorderStyles.NoBorder
            };
            brandMark.Appearance.BackColor = UiTheme.Blue600;
            brandMark.Appearance.Options.UseBackColor = true;

            LabelControl markIcon = new()
            {
                Text = "\uE7F4",
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None
            };
            markIcon.Appearance.Font = new Font("Segoe MDL2 Assets", 19F, FontStyle.Regular);
            markIcon.Appearance.ForeColor = UiTheme.White;
            markIcon.Appearance.Options.UseFont = true;
            markIcon.Appearance.Options.UseForeColor = true;
            markIcon.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
            markIcon.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            markIcon.Appearance.Options.UseTextOptions = true;
            brandMark.Controls.Add(markIcon);

            LabelControl brandTitle = new()
            {
                Text = "DRONE",
                Location = new Point(70, 21),
                AutoSizeMode = LabelAutoSizeMode.None,
                Size = new Size(150, 22)
            };
            UiTheme.ConfigureLabel(brandTitle, 14F, FontStyle.Bold, UiTheme.White);

            LabelControl brandSubtitle = new()
            {
                Text = "MISSION CONTROL",
                Location = new Point(70, 45),
                AutoSizeMode = LabelAutoSizeMode.None,
                Size = new Size(150, 18)
            };
            UiTheme.ConfigureLabel(brandSubtitle, 7.5F, FontStyle.Bold, UiTheme.Slate300);

            brand.Controls.Add(brandMark);
            brand.Controls.Add(brandTitle);
            brand.Controls.Add(brandSubtitle);
            return brand;
        }

        private void AddMenuButton(string title)
        {
            SimpleButton button = new()
            {
                Text = $"  {menuIcons[title]}   {title}",
                Size = new Size(212, 42),
                Margin = new Padding(0, 0, 0, 6),
                Cursor = Cursors.Hand,
                ButtonStyle = BorderStyles.NoBorder
            };
            button.Appearance.Font = new Font("Segoe MDL2 Assets", 9.5F, FontStyle.Regular);
            button.Appearance.BackColor = UiTheme.Navy950;
            button.Appearance.ForeColor = UiTheme.Slate300;
            button.Appearance.Options.UseFont = true;
            button.Appearance.Options.UseBackColor = true;
            button.Appearance.Options.UseForeColor = true;
            button.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
            button.Appearance.Options.UseTextOptions = true;
            button.Click += (sender, e) => ShowPage(title);

            menuButtons[title] = button;
            navigationPanel.Controls.Add(button);
        }

        private void ShowPage(string title)
        {
            try
            {
                Control view = pages[title]();
                ClearContent();
                UiTheme.ApplyTheme(view, darkMode);

                if (view is Form form)
                {
                    form.TopLevel = false;
                    form.FormBorderStyle = FormBorderStyle.None;
                }

                view.Dock = DockStyle.Fill;
                content.Controls.Add(view);
                view.Show();

                pageTitle.Text = title;
                pageSubtitle.Text = pageDescriptions[title];

                foreach (var (name, button) in menuButtons)
                {
                    bool active = name == title;
                    button.Appearance.BackColor = active ? UiTheme.Blue600 : UiTheme.Navy950;
                    button.Appearance.ForeColor = active ? UiTheme.White : UiTheme.Slate300;
                    button.Appearance.Options.UseBackColor = true;
                    button.Appearance.Options.UseForeColor = true;
                }
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
        }

        private void ToggleTheme()
        {
            darkMode = !darkMode;
            UserLookAndFeel.Default.SetSkinStyle("WXI", darkMode ? "Darkness" : "Default");
            UiTheme.SetDarkMode(darkMode);
            ApplyShellTheme();
            themeButton.Text = darkMode ? "Açık Mod" : "Koyu Mod";
            UiTheme.ApplyTheme(content, darkMode);
        }

        private void ApplyShellTheme()
        {
            BackColor = UiTheme.Workspace;
            sidebar.Appearance.BackColor = UiTheme.Navy950;
            sidebar.Appearance.Options.UseBackColor = true;
            content.Appearance.BackColor = UiTheme.Workspace;
            content.Appearance.Options.UseBackColor = true;
            header.Appearance.BackColor = UiTheme.Navy800;
            header.Appearance.Options.UseBackColor = true;
            pageTitle.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            pageSubtitle.Appearance.ForeColor = UiTheme.TextSecondaryDark;
            sessionLabel.Appearance.ForeColor = UiTheme.Blue600;
            themeButton.Appearance.BackColor = UiTheme.Navy900;
            themeButton.Appearance.ForeColor = UiTheme.TextPrimaryDark;

            foreach (var (name, button) in menuButtons)
            {
                bool active = pageTitle.Text == name;
                button.Appearance.BackColor = active ? UiTheme.Blue600 : UiTheme.Navy950;
                button.Appearance.ForeColor = active ? UiTheme.White : UiTheme.Slate300;
            }
        }

        private void ClearContent()
        {
            while (content.Controls.Count > 0)
            {
                Control control = content.Controls[0];
                control.Dispose();
                content.Controls.Remove(control);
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
            PanelControl panel = new()
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyles.NoBorder
            };
            panel.Appearance.BackColor = color;
            panel.Appearance.Options.UseBackColor = true;
            return panel;
        }

        private void Form1_Load(object? sender, EventArgs e)
        {
        }
    }
}
