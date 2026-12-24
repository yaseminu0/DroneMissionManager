using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text;
using DevExpress.XtraEditors;
using DroneMissionManager.Forms;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Pages
{
    // Tema seçimi (iki önizleme kartı) ve sistem bileşenlerinin gerçek durumu.
    public sealed class SettingsPage : XtraUserControl, ICommandPage, IThemeAware
    {
        private readonly ThemePreview darkCard;
        private readonly ThemePreview lightCard;
        private readonly HtmlView database = new();
        private readonly HtmlView assistant = new();
        private readonly HtmlView security = new();
        private readonly HtmlView mail = new();
        private readonly TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2 };
        private string? mailResult;
        private (HealthResult Result, long Milliseconds)? db, service, model;
        private bool busy;

        public SettingsPage(Action<bool> setTheme)
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(11, 5, 11, 7);

            Commands = new List<PageCommand>
            {
                new("Sistem", "Durumu Yenile", AppIcons.Refresh, async () => await RefreshStatusAsync())
                {
                    Hint = "Veritabanı ve yapay zekâ bileşenlerini yeniden denetler.",
                    CanExecute = () => !busy
                },
                new("Yapay Zekâ", "Model Ayarları", AppIcons.Assistant, async () => await EditAssistantAsync())
                {
                    Hint = "Ollama adresini (yalnızca bu bilgisayar) ve model adını değiştirir. Yalnızca yönetici.",
                    CanExecute = () => !busy && Security.UserSession.IsAdmin
                },
                new("Sistem", "Günlük Klasörü", AppIcons.Database, OpenLogFolder)
                {
                    Hint = "Geliştirici hata günlüğünün bulunduğu klasörü açar (parola/kod içermez)."
                },
                new("E-posta", "Test E-postası", AppIcons.Send, async () => await SendTestMailAsync())
                {
                    Hint = "SMTP ayarlarını denemek için oturumdaki kullanıcının e-posta adresine bir deneme iletisi gönderir.",
                    CanExecute = () => !busy && EmailService.IsConfigured
                }
            };

            darkCard = new ThemePreview(true, "Dark Command Navy", "Koyu lacivert komuta görünümü") { Dock = DockStyle.Fill };
            lightCard = new ThemePreview(false, "Light Silver Command", "Açık gümüş ofis görünümü") { Dock = DockStyle.Fill };
            darkCard.Click += (sender, e) => setTheme(true);
            lightCard.Click += (sender, e) => setTheme(false);
            TableLayoutPanel previews = new() { ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
            previews.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            previews.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            previews.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            darkCard.Margin = new Padding(0, 4, 8, 0);
            lightCard.Margin = new Padding(8, 4, 0, 0);
            previews.Controls.Add(darkCard, 0, 0);
            previews.Controls.Add(lightCard, 1, 0);

            for (int column = 0; column < 4; column++)
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            CardPanel theme = new("Görünüm", previews) { Margin = new Padding(5), Note = "Kartı tıklayın · bu bilgisayarda hatırlanır" };
            layout.Controls.Add(theme, 0, 0);
            layout.SetColumnSpan(theme, 4);
            layout.Controls.Add(new CardPanel("PostgreSQL Veritabanı", database) { Margin = new Padding(5) }, 0, 1);
            layout.Controls.Add(new CardPanel("Yapay Zekâ (Ollama)", assistant) { Margin = new Padding(5) }, 1, 1);
            layout.Controls.Add(new CardPanel("Güvenlik", security) { Margin = new Padding(5) }, 2, 1);
            layout.Controls.Add(new CardPanel("E-posta (SMTP)", mail) { Margin = new Padding(5), Note = "isteğe bağlı" }, 3, 1);
            Controls.Add(layout);

            ShowCards();
            ApplyTheme(UiTheme.IsDark);
            Load += async (sender, e) => await RefreshStatusAsync();
        }

        public IReadOnlyList<PageCommand> Commands { get; }
        public event EventHandler? CommandStateChanged;

        void IThemeAware.ApplyTheme(bool dark) => ApplyTheme(dark);

        private void ApplyTheme(bool dark)
        {
            BackColor = layout.BackColor = UiTheme.Workspace;
            darkCard.Invalidate();
            lightCard.Invalidate();
            ShowCards();
        }

        // Her denetim gerçekten çalıştırılır ve süresi ölçülür.
        private static async Task<(HealthResult, long)> Measure(IHealthCheck check, CancellationToken token)
        {
            Stopwatch watch = Stopwatch.StartNew();
            HealthResult result = await check.CheckAsync(token);
            return (result, watch.ElapsedMilliseconds);
        }

        private async Task RefreshStatusAsync()
        {
            SetBusy(true);
            db = service = model = null;
            ShowCards();
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            var results = await Task.WhenAll(
                Measure(new DatabaseHealthCheck(), timeout.Token),
                Measure(new OllamaServiceCheck(), timeout.Token),
                Measure(new OllamaModelCheck(), timeout.Token));
            if (IsDisposed)
                return;     // kullanıcı beklerken başka sayfaya geçmiş olabilir
            (db, service, model) = (results[0], results[1], results[2]);
            ShowCards();
            SetBusy(false);
        }

        private void ShowCards()
        {
            database.Show(() => Card(db, "Bağlantı", new[]
            {
                ("Sunucu", DatabaseHealthCheck.Endpoint ?? "Tanımlı değil"),
                ("Kaynak", "Ortam değişkeni"),
                ("Erişim", "EF Core 10 · Npgsql")
            }));
            assistant.Show(() =>
            {
                StringBuilder html = new(Card(service, "Ollama hizmeti", new[]
                {
                    ("Adres", AssistantSettings.Url.Authority),
                    ("Model", AssistantSettings.Model),
                    ("Zaman aşımı", $"{AiAssistantService.RequestTimeout.TotalSeconds:0} sn · iptal edilebilir")
                }, close: false));
                html.Append(Status(model, "Model durumu"));
                return html.Append("</div>").ToString();
            });
            security.Show(() => "<div class='page'>" +
                Html.Field("Oturum", Security.UserSession.Current?.DisplayName ?? "—") +
                Html.Field("Rol", Security.UserSession.Current == null ? "—"
                    : Common.DisplayText.Translate(Common.DisplayText.Roles, Security.UserSession.Current.Role)) +
                Html.Field("Parola saklama", "PBKDF2-SHA256 · tuzlu") +
                Html.Field("Hatalı giriş", $"Hesap başına {Security.AuthenticationService.MaximumFailures} denemede {Security.AuthenticationService.LockDuration.TotalMinutes:0} dk kilit") +
                Html.Field("Parola kuralı", Security.PasswordPolicy.ShortHint) +
                Html.Field("Yetki denetimi", "Okuma/yazma/silme veri katmanında · hesap her işlemde yeniden doğrulanır") +
                Html.Field("Eşzamanlılık", "PostgreSQL xmin ile iyimser kilit") +
                Html.Field("Denetim kaydı", "Veritabanında (AuditLog) · yönetici görür") +
                Html.Field("Hata günlüğü", Services.AppLog.Folder) + "</div>");
            // SMTP yalnızca ortam değişkenlerinden okunur; parola gösterilmez ve dosyaya yazılmaz.
            SmtpSettings? smtp = SmtpSettings.FromEnvironment();
            mail.Show(() => "<div class='page'>" +
                "<div class='row between'><div>Parola sıfırlama e-postası</div>" +
                Html.Badge(smtp == null ? "Tanımlı değil" : "Tanımlı", smtp == null ? StatusKind.Warning : StatusKind.Good) + "</div>" +
                Html.Field("Sunucu", smtp?.Endpoint ?? "—") +
                Html.Field("Gönderen", smtp?.From ?? "—") +
                Html.Field("Kaynak", "DRONE_SMTP_* ortam değişkenleri") +
                (mailResult != null ? $"<div class='muted' style='margin-top: 6px;'>{Html.Text(mailResult)}</div>"
                    : smtp == null ? "<div class='muted' style='margin-top: 6px;'>Tanımlı değilken parolayı yönetici Kullanıcı Yönetimi sayfasından sıfırlar.</div>" : "") +
                "</div>");
        }

        // Ollama adresi/modeli: küçük bir giriş penceresi; adres yalnızca loopback olabilir.
        private async Task EditAssistantAsync()
        {
            using XtraForm dialog = new() { Text = "Yapay Zekâ Model Ayarları", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false };
            dialog.ClientSize = UiKit.Scale(420, 210);
            TextEdit url = new() { Text = AssistantSettings.Url.ToString() };
            TextEdit model = new() { Text = AssistantSettings.Model };
            LabelControl error = new() { AutoSizeMode = LabelAutoSizeMode.Vertical, Width = UiKit.Scale(376) };
            error.Appearance.ForeColor = UiTheme.Red600;
            int x = UiKit.Scale(22), y = UiKit.Scale(16), w = UiKit.Scale(376);
            foreach ((string caption, TextEdit edit) in new[] { ("Ollama adresi (yalnızca localhost)", url), ("Model adı", model) })
            {
                dialog.Controls.Add(new LabelControl { Text = caption, Location = new Point(x, y) });
                edit.Bounds = new Rectangle(x, y + UiKit.Scale(18), w, UiKit.Scale(28));
                dialog.Controls.Add(edit);
                y += UiKit.Scale(58);
            }
            error.Location = new Point(x, y);
            dialog.Controls.Add(error);
            SimpleButton save = UiKit.CreateButton("Kaydet", () =>
            {
                try
                {
                    AssistantSettings.Save(url.Text, model.Text);
                    dialog.DialogResult = DialogResult.OK;
                }
                catch (Exception exception)
                {
                    error.Text = Common.ErrorMessages.From(exception);
                }
            }, "primary");
            save.Bounds = new Rectangle(x + w - UiKit.Scale(110), dialog.ClientSize.Height - UiKit.Scale(46), UiKit.Scale(110), UiKit.Scale(32));
            dialog.Controls.Add(save);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                Services.AuditService.Write("Update", "Settings", null, $"Yapay zekâ ayarı: {AssistantSettings.Url.Authority} · {AssistantSettings.Model}");
                UiKit.Notify("Yapay zekâ ayarları kaydedildi.");
                await RefreshStatusAsync();
            }
        }

        private static void OpenLogFolder()
        {
            try
            {
                Directory.CreateDirectory(Services.AppLog.Folder);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Services.AppLog.Folder) { UseShellExecute = true });
            }
            catch (Exception exception)
            {
                UiKit.ShowError(exception);
            }
        }

        private async Task SendTestMailAsync()
        {
            SmtpSettings? smtp = SmtpSettings.FromEnvironment();
            string? to = Security.UserSession.Current?.Email;
            if (smtp == null || string.IsNullOrWhiteSpace(to))
                return;
            SetBusy(true);
            mailResult = "Gönderiliyor...";
            ShowCards();
            mailResult = await Task.Run(() =>
            {
                try
                {
                    new EmailService(smtp).Send(to, "DroneMissionManager SMTP denemesi",
                        "Bu ileti, Ayarlar sayfasındaki SMTP denemesi için gönderildi.");
                    return $"Deneme iletisi {to} adresine gönderildi.";
                }
                catch (Exception exception)
                {
                    return "Gönderilemedi: " + Common.ErrorMessages.From(exception);
                }
            });
            if (IsDisposed)
                return;
            ShowCards();
            SetBusy(false);
        }

        private static string Card((HealthResult Result, long Milliseconds)? check, string title,
            (string, string)[] fields, bool close = true)
        {
            StringBuilder html = new("<div class='page'>");
            html.Append(Status(check, title));
            foreach (var (label, value) in fields)
                html.Append(Html.Field(label, value));
            return close ? html.Append("</div>").ToString() : html.ToString();
        }

        private static string Status((HealthResult Result, long Milliseconds)? check, string title)
        {
            if (check is not var (result, ms))
                return $"<div class='field'><div class='label'>{Html.Text(title)}</div>{Html.Badge("Denetleniyor", StatusKind.Neutral)}</div>";
            return $"<div class='field'><div class='label'>{Html.Text(title)}</div>" +
                   Html.Badge(result.IsHealthy ? $"Çalışıyor · {ms} ms" : "Bağlantı yok", result.IsHealthy ? StatusKind.Good : StatusKind.Critical) +
                   "</div>" + (result.IsHealthy ? "" : $"<div class='muted' style='margin: 4px 0px 6px 0px;'>{Html.Text(result.Message)}</div>");
        }

        private void SetBusy(bool value)
        {
            busy = value;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    // Temanın küçük bir resmi: yan menü, başlık, kartlar ve vurgu rengi. Etkin tema işaretlidir.
    internal sealed class ThemePreview : Control
    {
        private readonly bool dark;
        private readonly string title;
        private readonly string subtitle;
        private bool hot;

        public ThemePreview(bool dark, string title, string subtitle)
        {
            this.dark = dark;
            this.title = title;
            this.subtitle = subtitle;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.SurfaceDark);
            bool active = UiTheme.IsDark == dark;
            var p = UiTheme.PreviewOf(dark);

            Rectangle frame = new(1, 1, Width - 3, Height - 3);
            using (GraphicsPath outline = Drawing.RoundedRectangle(frame, UiKit.Scale(10)))
            {
                using SolidBrush fill = new(UiTheme.SurfaceDarkElevated);
                using Pen edge = new(active ? UiTheme.Cyan : hot ? UiTheme.Blue600 : UiTheme.BorderDark, active ? 2F : 1F);
                g.FillPath(fill, outline);
                g.DrawPath(edge, outline);
            }

            // Küçük ekran resmi
            int pad = UiKit.Scale(12), textHeight = UiKit.Scale(46);
            Rectangle screen = new(pad, pad, Width - pad * 2, Height - pad * 2 - textHeight);
            if (screen.Height > 30)
            {
                using GraphicsPath clip = Drawing.RoundedRectangle(screen, UiKit.Scale(6));
                g.SetClip(clip);
                using (SolidBrush b = new(p.Workspace)) g.FillRectangle(b, screen);
                int side = screen.Width / 6, top = screen.Height / 7;
                using (SolidBrush b = new(p.Sidebar)) g.FillRectangle(b, screen.X, screen.Y, side, screen.Height);
                using (SolidBrush b = new(p.Header)) g.FillRectangle(b, screen.X + side, screen.Y, screen.Width - side, top);
                using (SolidBrush b = new(p.Cyan)) g.FillRectangle(b, screen.X, screen.Y + top * 2, 3, top / 2);
                using (SolidBrush b = new(Color.FromArgb(160, Color.White)))
                    for (int i = 0; i < 4; i++)
                        g.FillRectangle(b, screen.X + side / 4, screen.Y + top * (2 + i) + top / 6, side / 2, Math.Max(2, top / 6));
                int gap = Math.Max(4, screen.Width / 60), cardTop = screen.Y + top + gap;
                int cardWidth = (screen.Width - side - gap * 4) / 3;
                for (int i = 0; i < 3; i++)
                {
                    Rectangle card = new(screen.X + side + gap + i * (cardWidth + gap), cardTop, cardWidth, top);
                    using SolidBrush cb = new(p.Card);
                    using Pen ce = new(p.Border);
                    g.FillRectangle(cb, card);
                    g.DrawRectangle(ce, card);
                    using SolidBrush accent = new(i == 1 ? p.Cyan : p.Accent);
                    g.FillRectangle(accent, card.X + 4, card.Y + card.Height / 2, card.Width / 2, Math.Max(2, card.Height / 6));
                }
                Rectangle big = new(screen.X + side + gap, cardTop + top + gap, screen.Width - side - gap * 2, screen.Bottom - cardTop - top - gap * 2);
                using (SolidBrush cb = new(p.Card)) g.FillRectangle(cb, big);
                using (Pen ce = new(p.Border)) g.DrawRectangle(ce, big);
                using (Pen line = new(p.Accent, 2))
                    g.DrawLines(line, Enumerable.Range(0, 8).Select(i => new Point(
                        big.X + 8 + i * (big.Width - 16) / 7, big.Bottom - 8 - (int)((big.Height - 16) * (0.3 + 0.5 * Math.Abs(Math.Sin(i * 0.9))))))
                        .ToArray());
                g.ResetClip();
            }

            int textTop = Height - pad - textHeight + UiKit.Scale(6);
            TextRenderer.DrawText(g, title, AppFonts.Heading(11F), new Point(pad, textTop), UiTheme.TextPrimaryDark);
            TextRenderer.DrawText(g, subtitle, AppFonts.Body(8.5F), new Point(pad, textTop + UiKit.Scale(22)), UiTheme.TextSecondaryDark);
            if (active)
            {
                int size = UiKit.Scale(24);
                Rectangle check = new(Width - pad - size, textTop + UiKit.Scale(6), size, size);
                using SolidBrush circle = new(UiTheme.Cyan);
                g.FillEllipse(circle, check);
                using Pen tick = new(Color.White, 2.2F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLines(tick, new[]
                {
                    new Point(check.X + size * 27 / 100, check.Y + size / 2),
                    new Point(check.X + size * 44 / 100, check.Y + size * 67 / 100),
                    new Point(check.X + size * 74 / 100, check.Y + size * 34 / 100)
                });
            }
        }
    }
}
