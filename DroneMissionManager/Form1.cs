using DevExpress.Utils;
using DevExpress.Utils.Animation;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Alerter;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DroneMissionManager.Common;
using DroneMissionManager.Forms;
using DroneMissionManager.Pages;
using DroneMissionManager.Security;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager
{
    // Ana pencere: komut çubuğu (Ribbon), yan menü (Accordion), içerik ve durum çubuğu.
    public partial class Form1 : RibbonForm
    {
        private sealed record PageInfo(
            string Group, string Title, string Description, string Icon, string Help, Func<Control> Create,
            bool AdminOnly = false);

        private const string HomePage = "Kontrol Paneli";
        private const string SearchTitle = "Arama";
        private const int SidebarWidth = 240;
        private const int CompactSidebarWidth = 60;

        private readonly IReadOnlyList<PageInfo> pages;
        private readonly Dictionary<string, AccordionControlElement> menuItems = new();
        private readonly CommandBar commandBar = new();

        private readonly RibbonControl ribbon = new();
        private readonly RibbonStatusBar statusBar = new();
        private readonly RibbonPage commandPage = new("İşlemler");

        private readonly PanelControl sidebar = CreatePanel(DockStyle.Left);
        private readonly AccordionControl menu = new() { Dock = DockStyle.Fill };
        private readonly PanelControl header = CreatePanel(DockStyle.Top);
        private readonly PanelControl content = CreatePanel(DockStyle.Fill);
        private readonly LabelControl pageTitle = new();
        private readonly LabelControl pageSubtitle = new();
        private readonly BrandMark brandMark = new() { Dock = DockStyle.Fill };

        private readonly ButtonEdit searchBox = new() { Width = 260 };
        private readonly SimpleButton alertButton;
        private readonly UserBadge userBadge = new();
        private readonly PopupMenu userMenu = new();
        private readonly AlertPanel alertPanel;
        private readonly ConnectionBar connectionBar;
        private readonly AlertControl toasts = new() { AutoFormDelay = 3500, FormMaxCount = 3, ShowPinButton = false };
        private readonly TransitionManager transitions = new();

        // Durum çubuğunda teknik ayrıntı yoktur; bağlantı ayrıntıları Sistem İzleme sayfasındadır.
        private readonly BarStaticItem systemStatus = new();
        private bool? serverHealthy;
        private bool? assistantHealthy;
        private int? droneCount;
        private readonly BarStaticItem clock = new() { Alignment = BarItemLinkAlignment.Right };
        private readonly System.Windows.Forms.Timer clockTimer = new() { Interval = 1000 };
        private readonly System.Windows.Forms.Timer healthTimer = new() { Interval = 60_000 };

        private ICommandPage? activeCommands;
        private PageInfo? currentPage;
        private string searchText = "";
        private bool darkMode = UiTheme.IsDark;
        private int alertCount;

        // Kullanıcı "Oturumu Kapat" dediyse Program giriş ekranını yeniden açar.
        public bool SignedOut { get; private set; }

        public Form1()
        {
            pages = new List<PageInfo>
            {
                new("Operasyon", HomePage, "Operasyonel durumun genel görünümü", AppIcons.Dashboard,
                    "Gösterge kartına tıklayınca alttaki ilgili bölüm süzülür veya vurgulanır; çift tıklayınca sayfası açılır. Harita sürüklenerek kaydırılır, fare tekerleğiyle imlecin olduğu yere yakınlaşılır; il seçimi Son Görevler tablosunu süzer. Sütun grafiğinde bir duruma tıklamak tabloyu o duruma göre süzer. Bütün değerler veritabanındaki kayıtlardan hesaplanır; görev noktaları il veya ilçe merkezidir, canlı GPS değildir.",
                    () => new DashboardPage(Navigate, (page, id) => Navigate(page, id), CreateRecord)),
                new("Operasyon", "İHA Yönetimi", "İHA filosu, batarya ve durum yönetimi", AppIcons.Drone,
                    "Yeni Kayıt ile İHA ekleyin. Bir karta tek tıklama ayrıntıları gösterir, çift tıklama düzenleme penceresini açar. Kartlar ve Tablo düğmeleri görünümü değiştirir.",
                    () => new DroneForm()),
                new("Operasyon", "Görev Yönetimi", "Görev planlama ve İHA atama işlemleri", AppIcons.Mission,
                    "Listeden görev seçince ili haritada vurgulanır ve planlama uyarıları sağda görünür. Görevin haritada yer alması için konumda il adı geçmelidir.",
                    () => new MissionForm()),
                new("Operasyon", "Uçuş Kayıtları", "Kalkış, iniş ve uçuş süresi kayıtları", AppIcons.Flight,
                    "Uçuş süresi kalkış ve iniş zamanlarından hesaplanır. Uçuş sürüyorsa inişi boş bırakın, sonra kaydı düzenleyin.",
                    () => new FlightForm()),
                new("Operasyon", "Uçuş Günlükleri", "Uçuşlara ait olay ve sistem kayıtları", AppIcons.FlightLog,
                    "Olaylar zaman çizelgesinde veya tabloda gösterilir. Filtre düğmesi olay türüne ve tarihe göre süzer.",
                    () => new FlightLogForm()),
                new("Operasyon", "Bakım Panosu", "İHA'ların bakım durumu", AppIcons.Maintenance,
                    "İHA kartını başka sütuna sürükleyince durumu veritabanında değişir. Aynı işi Bakıma Al ve Bakımı Bitir düğmeleri de yapar.",
                    () => new MaintenancePage()),
                new("Operasyon", "Bakım Kayıtları", "Bakım geçmişi, yapılan iş ve elverişlilik", AppIcons.Calendar,
                    "Açık kayıt İHA'yı uçuştan men eder. Kapatmak için yapılan iş ve uçuşa elverişlilik onayı gerekir; sonraki bakım tarihi/saati İHA hazırlığını belirler.",
                    () => new MaintenanceRecordForm()),
                new("Operasyon", "Pilotlar", "Pilotların uçuş ve görev istatistikleri", AppIcons.User,
                    "Pilotlar, Kullanıcı Yönetimi'ndeki operatör ve yönetici hesaplarıdır. Süreler uçuş kayıtlarından hesaplanır.",
                    () => new Pages.PilotsPage()),
                new("Analiz", SearchTitle, "Bütün kayıtlarda tek kutudan arama", AppIcons.Search,
                    "Birden çok kelime yazarsanız hepsini içeren kayıtlar bulunur. Kaydı açmak için satıra çift tıklayın.",
                    () => new SearchPage(searchText, Navigate)),
                new("Analiz", "Yapay Zekâ Asistanı", "Veri destekli operasyonel analiz", AppIcons.Assistant,
                    "Sayım ve süre soruları veritabanından hesaplanır. Diğer yanıtlar yerel yapay zekâ modelinin yorumudur; sayıları tablolardan doğrulayın.",
                    () => new AiAssistantForm()),
                new("Analiz", "Raporlar", "Raporlar ve analiz grafikleri", AppIcons.Report,
                    "Rapor türünü seçin; önizleme, veri tablosu ve analiz sekmeleri birlikte yenilenir. Çıktı düğmeleri PDF, Excel ve CSV dosyası üretir.",
                    () => new ReportsPage()),
                new("Sistem", "Kullanıcı Yönetimi", "Hesaplar, roller ve erişim yetkileri", AppIcons.Users,
                    "Yalnızca yöneticiler görür. Kullanıcılar silinmez, devre dışı bırakılır. Düzenlemede parola alanı boş bırakılırsa parola değişmez.",
                    () => new UserForm(), AdminOnly: true),
                new("Sistem", "Denetim Kaydı", "Kim, ne zaman, hangi işlemi yaptı", AppIcons.Shield,
                    "Kayıt ekleme/güncelleme/silme, giriş, kilit ve parola olayları. Parola, kod ve parola özeti yazılmaz. Salt okunurdur.",
                    () => new Pages.AuditPage(), AdminOnly: true),
                new("Sistem", "Sistem İzleme", "Bağlantı, oturum ve başarım bilgileri", AppIcons.Monitor,
                    "Bağlantı süreleri sayfa açılınca ölçülür. Oturum kayıtları uygulama kapanınca silinir.",
                    () => new MonitorPage()),
                new("Sistem", "Ayarlar", "Tema ve sistem bileşenleri", AppIcons.Settings,
                    "Seçtiğiniz tema bu bilgisayarda hatırlanır. Veritabanı bağlantısı DRONE_DB_CONNECTION ortam değişkeninden okunur.",
                    () => new SettingsPage(SetTheme)),
                new("Sistem", "Sistem Hakkında", "Uygulama sürümü ve ürün bilgileri", AppIcons.About,
                    "Uygulamanın kapsamı ve kullanılan teknolojiler.", () => new AboutPage())
            }.Where(page => !page.AdminOnly || UserSession.IsAdmin).ToList();

            alertButton = UiKit.CreateButton("", ToggleAlerts);
            alertPanel = new AlertPanel(OpenAlert) { Visible = false };
            connectionBar = new ConnectionBar(async () => await RefreshHealthAsync()) { Visible = false };

            InitializeInterface();
            ShowPage(HomePage);
        }

        private void InitializeInterface()
        {
            Text = "DroneMissionManager — İHA Filo ve Görev Yönetimi";
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1050, 650);
            IconOptions.SvgImage = AppIcons.Get(AppIcons.Drone);

            BuildCommandBar();
            BuildStatusBar();
            BuildSidebar();
            BuildHeader();
            transitions.Transitions.Add(new Transition
            {
                Control = content, TransitionType = new FadeTransition(), ShowWaitingIndicator = DefaultBoolean.False
            });
            transitions.FrameCount = 250;      // kısa ve göze batmayan geçiş
            // Geçiş sürerken yüklenen grafik ve tablolar bitince yeniden çizilir.
            transitions.AfterTransitionEnds += (transition, e) => content.Invalidate(true);

            // Eklenme sırası yerleşimi belirler: içerik kalan alanı doldurur.
            Controls.Add(alertPanel);       // en üstte durur, sayfayı daraltmaz
            Controls.Add(content);
            Controls.Add(connectionBar);
            Controls.Add(commandBar);       // başlığın hemen altında
            Controls.Add(header);
            Controls.Add(sidebar);
            Controls.Add(statusBar);
            Controls.Add(ribbon);
            Ribbon = ribbon;
            // Ribbon gizlidir: başlık çubuğu standart çizilir; komutlar CommandBar'dadır.
            RibbonVisibility = RibbonVisibility.Hidden;
            StatusBar = statusBar;
            ApplyShellTheme();

            content.Resize += (sender, e) => ArrangeAlerts();
            Resize += (sender, e) => FitSidebar();
            content.LocationChanged += (sender, e) => ArrangeAlerts();
            UiKit.Notified += ShowToast;
            UiKit.DataChanged += RefreshAlerts;
            FormClosing += (sender, e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing && !ConfirmLeave())
                    e.Cancel = true;
            };
            clockTimer.Tick += (sender, e) => UpdateClock();
            healthTimer.Tick += async (sender, e) => await RefreshHealthAsync();
            Load += async (sender, e) =>
            {
                clockTimer.Start();
                healthTimer.Start();
                ActiveControl = menu;      // imleç arama kutusunda başlamasın
                UserSession.Ended += OnSessionEnded;
                await RefreshHealthAsync();
            };
            FormClosed += (sender, e) =>
            {
                UiKit.Notified -= ShowToast;
                UserSession.Ended -= OnSessionEnded;
                UiKit.DataChanged -= RefreshAlerts;
                clockTimer.Dispose();
                healthTimer.Dispose();
                toasts.Dispose();
                transitions.Dispose();
            };
        }

        // Ribbon, tek satırlık komut çubuğu olarak kullanılır; gezinme yalnızca yan menüdedir.
        private void BuildCommandBar()
        {
            ribbon.RibbonStyle = RibbonControlStyle.Office2019;
            ribbon.CommandLayout = CommandLayout.Simplified;
            ribbon.ShowPageHeadersMode = ShowPageHeadersMode.Hide;
            ribbon.ShowApplicationButton = DefaultBoolean.False;
            ribbon.ShowDisplayOptionsMenuButton = DefaultBoolean.False;
            ribbon.ShowExpandCollapseButton = DefaultBoolean.False;
            ribbon.ToolbarLocation = RibbonQuickAccessToolbarLocation.Hidden;
            ribbon.ShowToolbarCustomizeItem = false;
            ribbon.StatusBar = statusBar;
            ribbon.Pages.Add(commandPage);
            // Ribbon yalnızca başlık çubuğu, durum çubuğu ve açılır menüler için kalır;
            // komutlar altındaki ince komut çubuğundadır.
        }

        // Sağdaki görünüm komutları; tema yazısı açık temaya göre değişir.
        private IEnumerable<PageCommand> ViewCommands() => new[]
        {
            new PageCommand("Görünüm", darkMode ? "Açık Tema" : "Koyu Tema", AppIcons.Theme, ToggleTheme)
                { Hint = "Açık ve koyu görünüm arasında geçiş yapar. Seçim bu bilgisayarda hatırlanır." },
            new PageCommand("Görünüm", "Yan Menü", AppIcons.Sidebar, ToggleSidebar)
                { Hint = "Yan menüyü daraltır veya genişletir." },
            new PageCommand("Görünüm", "Yardım", AppIcons.Help, ShowHelp)
                { Hint = "Açık sayfanın nasıl kullanılacağını anlatır." }
        };

        private void BuildStatusBar()
        {
            statusBar.Ribbon = ribbon;
            foreach (BarStaticItem item in new[] { systemStatus, clock })
            {
                item.PaintStyle = BarItemPaintStyle.CaptionGlyph;
                ribbon.Items.Add(item);
                statusBar.ItemLinks.Add(item);
            }
            UpdateSystemStatus();
            UpdateClock();
        }

        private void BuildSidebar()
        {
            sidebar.Width = SidebarWidth;
            menu.ViewType = AccordionControlViewType.HamburgerMenu;
            menu.AllowItemSelection = true;
            menu.OptionsMinimizing.NormalWidth = SidebarWidth;
            menu.OptionsMinimizing.MinimizedWidth = CompactSidebarWidth;
            menu.ScrollBarMode = ScrollBarMode.Fluent;
            foreach (AppearanceObject appearance in new[]
                     { menu.Appearance.Item.Normal, menu.Appearance.Item.Hovered, menu.Appearance.Item.Pressed })
            {
                appearance.Font = AppFonts.Body(9.75F);
                appearance.Options.UseFont = true;
            }
            menu.StateChanged += (sender, e) => ArrangeSidebar();
            menu.CustomDrawElement += DrawMenuElement;

            // Öğeler kök düzeydedir; menü daraltılınca simgeleri görünmeye devam eder.
            foreach (var group in pages.GroupBy(page => page.Group))
            {
                if (menu.Elements.Count > 0)
                    menu.Elements.Add(new AccordionControlSeparator());

                foreach (PageInfo page in group)
                {
                    AccordionControlElement item = new(ElementStyle.Item)
                    {
                        Text = page.Title,
                        Hint = page.Description
                    };
                    item.ImageOptions.SvgImage = AppIcons.Get(page.Icon);
                    item.ImageOptions.SvgImageSize = new Size(20, 20);
                    item.Click += (sender, e) => Navigate(page.Title);
                    menuItems[page.Title] = item;
                    menu.Elements.Add(item);
                }
            }

            sidebar.Controls.Add(menu);
            sidebar.Controls.Add(CreateBrand());
        }

        private PanelControl CreateBrand()
        {
            // Logo ve ad kendi çizilir: yazı alana sığacak şekilde ölçülür, kesilmez.
            PanelControl brand = CreatePanel(DockStyle.Top);
            brand.Height = UiKit.Scale(74);
            brand.Controls.Add(brandMark);
            return brand;
        }

        private void BuildHeader()
        {
            header.Height = 68;
            pageTitle.Location = new Point(20, 8);
            UiTheme.ConfigureLabel(pageTitle, 18F, FontStyle.Bold, UiTheme.TextPrimaryDark);
            pageSubtitle.Location = new Point(22, 42);
            UiTheme.ConfigureLabel(pageSubtitle, 9F, FontStyle.Regular, UiTheme.TextSecondaryDark);

            UiTheme.ConfigureInput(searchBox);
            searchBox.Properties.NullValuePrompt = "Ara...";
            searchBox.Properties.Buttons.Clear();
            searchBox.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Glyph) { IsLeft = true, ToolTip = "Ara (Enter)" });
            searchBox.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Clear) { Visible = false, ToolTip = "Temizle" });
            searchBox.EditValueChanged += (sender, e) => searchBox.Properties.Buttons[1].Visible = searchBox.Text.Length > 0;
            searchBox.ButtonClick += (sender, e) =>
            {
                if (e.Button.Kind == ButtonPredefines.Clear)
                {
                    searchBox.Text = "";
                    searchBox.Focus();
                }
                else
                    OpenSearch();
            };
            searchBox.KeyDown += (sender, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                    return;
                e.Handled = e.SuppressKeyPress = true;
                OpenSearch();
            };
            alertButton.Size = new Size(UiKit.Scale(42), UiKit.Scale(36));
            alertButton.ToolTip = "Bildirimler";
            alertButton.Paint += DrawAlertBadge;
            BuildUserMenu();

            header.Controls.Add(pageTitle);
            header.Controls.Add(userBadge);
            header.Controls.Add(pageSubtitle);
            header.Controls.Add(searchBox);
            header.Controls.Add(alertButton);
            header.Resize += (sender, e) => ArrangeHeader();
            ArrangeHeader();
        }

        private void ArrangeHeader()
        {
            userBadge.Location = new Point(header.Width - userBadge.Width - 14, (header.Height - userBadge.Height) / 2);
            alertButton.Location = new Point(userBadge.Left - alertButton.Width - 10, (header.Height - alertButton.Height) / 2);
            searchBox.Width = Math.Max(UiKit.Scale(160), Math.Min(UiKit.Scale(300), header.Width / 4));
            searchBox.Location = new Point(alertButton.Left - searchBox.Width - 12, (header.Height - searchBox.Height) / 2);
        }

        private void BuildUserMenu()
        {
            userMenu.Manager = ribbon.Manager;
            BarHeaderItem who = new() { Caption = UserSession.Current?.DisplayName ?? "" };
            BarButtonItem password = new() { Caption = "Parolayı Değiştir" };
            BarButtonItem signOut = new() { Caption = "Oturumu Kapat" };
            password.ItemClick += (sender, e) => ChangePassword();
            signOut.ItemClick += (sender, e) => SignOut();
            foreach (BarItem item in new BarItem[] { who, password, signOut })
            {
                ribbon.Items.Add(item);
                userMenu.ItemLinks.Add(item);
            }
            userMenu.ItemLinks[2].BeginGroup = true;
            userBadge.Click += (sender, e) => userMenu.ShowPopup(userBadge.PointToScreen(new Point(0, userBadge.Height + 4)));
            RefreshMenuIcons();
        }

        private void RefreshMenuIcons()
        {
            if (userMenu.ItemLinks.Count < 3)
                return;
            userMenu.ItemLinks[1].Item.ImageOptions.SvgImage = AppIcons.Get(AppIcons.Key);
            userMenu.ItemLinks[2].Item.ImageOptions.SvgImage = AppIcons.Get(AppIcons.SignOut);
        }

        // Oturum veri katmanında sonlandırıldı (hesap devre dışı). Ana pencere kapanır, giriş ekranı açılır.
        private void OnSessionEnded()
        {
            if (IsDisposed || !IsHandleCreated)
                return;
            BeginInvoke(() =>
            {
                if (IsDisposed || SignedOut)
                    return;
                XtraMessageBox.Show(this, UserSession.EndReason ?? "Oturum sonlandırıldı.", "Oturum Kapatıldı",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SignedOut = true;
                Close();
            });
        }

        private void ChangePassword()
        {
            using ChangePasswordDialog dialog = new();
            if (dialog.ShowDialog(this) == DialogResult.OK)
                UiKit.Notify("Parolanız değiştirildi.");
        }

        private void SignOut()
        {
            if (!ConfirmLeave() || !UiKit.Confirm("Oturum kapatılsın mı? Giriş ekranına dönülecek."))
                return;
            SignedOut = true;
            Close();
        }

        // Açık sayfada kaydedilmemiş değişiklik varsa kullanıcıya sorulur.
        private bool ConfirmLeave() =>
            content.Controls.Count == 0 || content.Controls[0] is not IUnsavedChanges page || page.ConfirmLeave();

        // Seçili menü öğesinin solunda camgöbeği bir şerit çizilir.
        private void DrawMenuElement(object? sender, CustomDrawElementEventArgs e)
        {
            if (e.Element != menu.SelectedElement)
                return;
            e.DrawHeaderBackground();
            e.DrawElementSelection();
            e.DrawImage();
            e.DrawText();
            Rectangle bounds = e.ObjectInfo.HeaderBounds;
            e.Cache.FillRectangle(UiTheme.Cyan, new Rectangle(bounds.X, bounds.Y + 6, 3, bounds.Height - 12));
            e.Handled = true;
        }

        private void DrawAlertBadge(object? sender, PaintEventArgs e)
        {
            if (alertCount == 0)
                return;
            string text = alertCount > 99 ? "99+" : alertCount.ToString();
            Font font = AppFonts.Body(7F, FontStyle.Bold);
            Size size = TextRenderer.MeasureText(text, font);
            int width = Math.Max(UiKit.Scale(16), size.Width + 4), height = UiKit.Scale(16);
            Rectangle badge = new(alertButton.Width - width - 2, 2, width, height);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using System.Drawing.Drawing2D.GraphicsPath path = Drawing.RoundedRectangle(badge, height / 2);
            using SolidBrush fill = new(UiTheme.Red600);
            e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, text, font, badge, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void OpenSearch()
        {
            searchText = searchBox.Text.Trim();
            Navigate(SearchTitle);
        }

        private void Navigate(string title) => Navigate(title, null);

        // Sayfa, tıklama olayı bittikten sonra değiştirilir; tıklanan düğme
        // kapanan sayfaya ait olabilir.
        private void Navigate(string title, int? recordId) => BeginInvoke(() =>
        {
            ShowPage(title);
            if (recordId.HasValue && content.Controls.Count > 0 && content.Controls[0] is IRecordPage page)
                page.SelectRecord(recordId.Value);
        });

        // Hızlı eylem: sayfayı açar ve boş kayıt formuna geçer.
        private void CreateRecord(string title) => BeginInvoke(() =>
        {
            ShowPage(title);
            if (currentPage?.Title == title && content.Controls.Count > 0 && content.Controls[0] is IRecordPage page)
                page.StartNewRecord();
        });

        private void ShowPage(string title)
        {
            if (currentPage != null && currentPage.Title != title && !ConfirmLeave())
            {
                if (menuItems.TryGetValue(currentPage.Title, out AccordionControlElement? stay))
                    menu.SelectedElement = stay;
                return;
            }
            bool animate = Visible && !transitions.IsTransition;
            try
            {
                PageInfo page = pages.First(p => p.Title == title);
                Control view = page.Create();
                if (animate)
                    transitions.StartTransition(content);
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

                currentPage = page;
                pageTitle.Text = page.Title;
                pageSubtitle.Text = page.Description;
                ShowCommands(view as ICommandPage);
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
            finally
            {
                if (animate)
                    transitions.EndTransition();
                // Sayfa açılamazsa menü açık kalan sayfayı göstermeye devam eder.
                if (menuItems.TryGetValue(pageTitle.Text, out AccordionControlElement? item))
                    menu.SelectedElement = item;
            }
        }

        // Açık sayfanın komutları komut çubuğuna yerleştirilir.
        private void ShowCommands(ICommandPage? page)
        {
            if (activeCommands != null)
                activeCommands.CommandStateChanged -= OnCommandStateChanged;
            activeCommands = page;
            // Aynı gruptaki komutlar yan yana durur; grup sırası sayfadaki ilk görünüşe göredir.
            commandBar.SetCommands((page?.Commands ?? []).GroupBy(command => command.Group).SelectMany(group => group),
                ViewCommands());
            if (page != null)
                page.CommandStateChanged += OnCommandStateChanged;
        }

        private void OnCommandStateChanged(object? sender, EventArgs e) => commandBar.RefreshStates();

        private void ToggleTheme() => SetTheme(!darkMode);

        private void SetTheme(bool dark)
        {
            darkMode = dark;
            AppSkin.Apply(dark);
            UserPreferences.SaveDarkMode(dark);
            ApplyShellTheme();
            UiTheme.ApplyTheme(content, dark);
            // Simgeler temanın rengiyle yeniden üretilir.
            foreach (PageInfo page in pages)
                if (menuItems.TryGetValue(page.Title, out AccordionControlElement? item))
                    item.ImageOptions.SvgImage = AppIcons.Get(page.Icon);
            ShowCommands(activeCommands);   // tema düğmesinin yazısı değişir
            RefreshMenuIcons();
            _ = RefreshHealthAsync();
        }

        private void ApplyShellTheme()
        {
            foreach (PanelControl panel in new[] { sidebar, header })
                SetBackColor(panel, UiTheme.Navy800);
            foreach (PanelControl brand in sidebar.Controls.OfType<PanelControl>())
                SetBackColor(brand, UiTheme.Navy800);
            SetBackColor(content, UiTheme.Workspace);

            pageTitle.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            pageSubtitle.Appearance.ForeColor = UiTheme.TextSecondaryDark;
            brandMark.Invalidate();
            UiTheme.ConfigureInput(searchBox);
            searchBox.Properties.Buttons[0].ImageOptions.SvgImage = AppIcons.Get(AppIcons.Search);
            searchBox.Properties.Buttons[0].ImageOptions.SvgImageSize = new Size(16, 16);
            UiTheme.ConfigureButton(alertButton);
            alertButton.ImageOptions.SvgImage = AppIcons.Get(AppIcons.Bell);
            alertButton.ImageOptions.ImageToTextAlignment = ImageAlignToText.None;
            userBadge.ApplyTheme();
            UiTheme.ApplyTheme(alertPanel, darkMode);
            connectionBar.ApplyTheme(darkMode);
            commandBar.ApplyTheme();
        }

        // Dar pencerede menü kendiliğinden daralır; kullanıcı elle değiştirdiyse ona dokunulmaz.
        private bool sidebarChosen;

        private void FitSidebar()
        {
            if (sidebarChosen || WindowState == FormWindowState.Minimized)
                return;
            AccordionControlState wanted = ClientSize.Width < UiKit.Scale(1040)
                ? AccordionControlState.Minimized : AccordionControlState.Normal;
            if (menu.OptionsMinimizing.State != wanted)
                menu.OptionsMinimizing.State = wanted;
        }

        private void ToggleSidebar()
        {
            sidebarChosen = true;
            SwitchSidebar();
        }

        private void SwitchSidebar() =>
            menu.OptionsMinimizing.State = menu.OptionsMinimizing.State == AccordionControlState.Normal
                ? AccordionControlState.Minimized
                : AccordionControlState.Normal;

        private void ArrangeSidebar()
        {
            bool compact = menu.OptionsMinimizing.State == AccordionControlState.Minimized;
            sidebar.Width = compact ? CompactSidebarWidth : SidebarWidth;
            brandMark.Compact = compact;
        }

        private void ShowHelp()
        {
            if (currentPage != null)
                UiKit.ShowInfo(currentPage.Help, currentPage.Title);
        }

        private void ShowToast(string message) =>
            toasts.Show(this, new AlertInfo("DroneMissionManager", message, AppIcons.Get(AppIcons.Healthy)));

        private void ToggleAlerts()
        {
            alertPanel.Visible = !alertPanel.Visible;
            ArrangeAlerts();
            if (alertPanel.Visible)
                RefreshAlerts();
        }

        private void ArrangeAlerts() => alertPanel.Bounds = new Rectangle(
            content.Right - alertPanel.Width - 8, content.Top + 8, alertPanel.Width, content.Height - 16);

        private void OpenAlert(string title, int? recordId)
        {
            alertPanel.Visible = false;     // açılan kaydın ayrıntılarını örtmesin
            Navigate(title, recordId);
        }

        // Bildirimler kayıtlardan hesaplanır; sorun çözülmeden listeden çıkmaz.
        private async void RefreshAlerts()
        {
            try
            {
                (List<OperationalAlert> alerts, int drones) = await Task.Run(() =>
                {
                    DataSnapshot snapshot = new SnapshotService().Load();
                    return (OperationalAlerts.Find(snapshot, DateTime.Now), snapshot.Drones.Count);
                });
                if (IsDisposed)
                    return;
                droneCount = drones;
                UpdateSystemStatus();
                alertPanel.ShowAlerts(alerts);
                alertCount = alerts.Count;
                alertButton.ToolTip = alerts.Count == 0 ? "Bildirim yok" : $"{alerts.Count} bildirim";
                alertButton.Invalidate();
            }
            catch (Exception exception)
            {
                if (!IsDisposed)
                    alertPanel.ShowUnavailable(ErrorMessages.From(exception));
            }
        }

        // Durum çubuğu, Ayarlar sayfasıyla aynı denetim sınıflarını kullanır.
        private async Task RefreshHealthAsync()
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            HealthResult[] results = await Task.WhenAll(
                new DatabaseHealthCheck().CheckAsync(timeout.Token),
                new OllamaModelCheck().CheckAsync(timeout.Token));

            if (IsDisposed)
                return;

            serverHealthy = results[0].IsHealthy;
            assistantHealthy = results[1].IsHealthy;
            UpdateSystemStatus();

            // Hesap başka bir yönetici tarafından devre dışı bırakıldıysa ya da rolü değiştiyse
            // bunu en geç bir dakika içinde fark et (veri işlemlerinde zaten anında denetlenir).
            if (serverHealthy == true)
            {
                try
                {
                    string? role = UserSession.Current?.Role;
                    await Task.Run(() => UserSession.Revalidate(force: true));
                    if (!IsDisposed && UserSession.Current != null && UserSession.Current.Role != role)
                        UiKit.Notify("Rolünüz değişti; yeni yetkiler uygulandı. Menü bir sonraki girişte güncellenir.");
                }
                catch (Common.DomainException)
                {
                    // Oturum sonlandı: OnSessionEnded pencereyi kapatır.
                }
                catch (Exception exception)
                {
                    Services.AppLog.Error(exception, "Oturum doğrulanamadı");
                }
            }
            connectionBar.Update(results[0]);
            RefreshAlerts();
        }

        // "Sistem Çevrimiçi · 2 İHA Kayıtlı · AI Asistan Aktif". İHA sayısı kayıtlı İHA'lardır;
        // uygulama İHA'lara canlı bağlanmadığı için "bağlı" denmez.
        private void UpdateSystemStatus()
        {
            if (serverHealthy == null)
            {
                systemStatus.Caption = "Sistem denetleniyor...";
                systemStatus.ImageOptions.SvgImage = AppIcons.Get(AppIcons.Waiting, UiTheme.TextSecondaryDark);
            }
            else
            {
                List<string> parts = new() { serverHealthy == true ? "Sistem Çevrimiçi" : "Sunucuya bağlanılamadı" };
                if (serverHealthy == true && droneCount is int count)
                    parts.Add($"{count} İHA Kayıtlı");
                if (assistantHealthy != null)
                    parts.Add(assistantHealthy == true ? "AI Asistan Aktif" : "AI Asistan Kapalı");
                systemStatus.Caption = string.Join("  ·  ", parts);
                systemStatus.ImageOptions.SvgImage = AppIcons.Get(serverHealthy == true ? AppIcons.Healthy : AppIcons.Offline,
                    serverHealthy == true ? UiTheme.Green600 : UiTheme.Red600);
            }
            systemStatus.ImageOptions.SvgImageSize = new Size(16, 16);
            systemStatus.Hint = "Bağlantı ayrıntıları Sistem İzleme sayfasındadır.";
        }

        private void UpdateClock() => clock.Caption = DateTime.Now.ToString("dd MMMM yyyy  HH:mm");

        private void ClearContent()
        {
            while (content.Controls.Count > 0)
            {
                Control control = content.Controls[0];
                control.Dispose();
                content.Controls.Remove(control);
            }
        }

        private static PanelControl CreatePanel(DockStyle dock) =>
            new() { Dock = dock, BorderStyle = BorderStyles.NoBorder };

        private static void SetBackColor(PanelControl panel, Color color)
        {
            panel.Appearance.BackColor = color;
            panel.Appearance.Options.UseBackColor = true;
        }

        private void Form1_Load(object? sender, EventArgs e)
        {
        }
    }
}

namespace DroneMissionManager.Forms
{
    // Yan menünün üstündeki logo ve ad. Yazı alana göre ölçülür; dar menüde yalnızca logo kalır.
    internal sealed class BrandMark : Control
    {
        private bool compact;

        public BrandMark()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Compact
        {
            get => compact;
            set { compact = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(UiTheme.Navy800);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int logo = UiKit.Scale(36);
            int left = compact ? (Width - logo) / 2 : UiKit.Scale(12);
            int top = (Height - logo) / 2;
            using (Image image = DevExpress.Utils.Svg.SvgBitmap.Create(AppIcons.Get(AppIcons.Drone))
                       .Render(new Size(logo, logo), null, DefaultBoolean.True, DefaultBoolean.False))
                g.DrawImage(image, left, top, logo, logo);
            if (compact)
                return;

            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            int textLeft = left + logo + UiKit.Scale(10), width = Width - textLeft - UiKit.Scale(8);
            if (width < 20)
                return;
            // Yazı sığmazsa küçülür; hiçbir zaman kesilmez.
            float titleSize = 15F, subtitleSize = 7.5F;
            Font title = AppFonts.Heading(titleSize), subtitle = AppFonts.Body(subtitleSize, FontStyle.Bold);
            while (titleSize > 9F && TextRenderer.MeasureText(g, "DRONE", title, Size.Empty, flags).Width > width)
                title = AppFonts.Heading(titleSize -= 0.5F);
            while (subtitleSize > 6F && TextRenderer.MeasureText(g, "MISSION MANAGER", subtitle, Size.Empty, flags).Width > width)
                subtitle = AppFonts.Body(subtitleSize -= 0.5F, FontStyle.Bold);
            Size titleText = TextRenderer.MeasureText(g, "DRONE", title, Size.Empty, flags);
            Size subtitleText = TextRenderer.MeasureText(g, "MISSION MANAGER", subtitle, Size.Empty, flags);
            int gap = UiKit.Scale(1);
            int y = (Height - titleText.Height - subtitleText.Height - gap) / 2;
            TextRenderer.DrawText(g, "DRONE", title, new Point(textLeft, y), UiTheme.TextPrimaryDark, flags);
            TextRenderer.DrawText(g, "MISSION MANAGER", subtitle, new Point(textLeft + 1, y + titleText.Height + gap),
                UiTheme.TextSecondaryDark, flags);
        }
    }

    // Başlıktaki kullanıcı rozeti: baş harfler, ad ve rol. Tıklayınca kullanıcı menüsü açılır.
    internal sealed class UserBadge : Control
    {
        private bool hot;

        public UserBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = UiKit.Scale(190, 44);
            Cursor = Cursors.Hand;
        }

        public void ApplyTheme() => Invalidate();

        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(UiTheme.Navy800);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Security.SessionUser? user = Security.UserSession.Current;
            if (hot)
            {
                using System.Drawing.Drawing2D.GraphicsPath back = Drawing.RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), 8);
                using SolidBrush hover = new(UiTheme.SurfaceDarkHover);
                g.FillPath(hover, back);
            }

            int size = Height - UiKit.Scale(10), top = (Height - size) / 2;
            Rectangle avatar = new(UiKit.Scale(4), top, size, size);
            using (System.Drawing.Drawing2D.LinearGradientBrush fill = new(avatar, UiTheme.GradientStart, UiTheme.Cyan, 45F))
                g.FillEllipse(fill, avatar);
            string initials = string.Concat((user?.FullName ?? "?").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2).Select(part => char.ToUpper(part[0], new System.Globalization.CultureInfo("tr-TR"))));
            TextRenderer.DrawText(g, initials, AppFonts.Heading(10F), avatar, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int left = avatar.Right + UiKit.Scale(9), width = Width - left - UiKit.Scale(20);
            TextRenderer.DrawText(g, user?.FullName ?? "", AppFonts.Body(9F, FontStyle.Bold),
                new Rectangle(left, top, width, size / 2 + 2), UiTheme.TextPrimaryDark,
                TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, user == null ? "" : Common.DisplayText.Translate(Common.DisplayText.Roles, user.Role),
                AppFonts.Body(8F), new Rectangle(left, top + size / 2 + 2, width, size / 2), UiTheme.Cyan,
                TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            // Açılır menü oku
            int x = Width - UiKit.Scale(14), y = Height / 2;
            using Pen arrow = new(UiTheme.TextSecondaryDark, 1.6F);
            g.DrawLines(arrow, new[] { new Point(x - 4, y - 2), new Point(x, y + 2), new Point(x + 4, y - 2) });
        }
    }
}
