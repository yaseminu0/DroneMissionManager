using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Assistant;
using DroneMissionManager.Services.Health;

namespace DroneMissionManager.Forms
{
    // Asistan sayfası: solda sohbet balonları, altta hazır sorular ve yazı alanı,
    // sağda gerçek ölçümler (model bağlantısı, yanıt süresi, kayıt sayıları).
    // Sayım soruları veritabanından hesaplanır; yalnızca yorum soruları modele gider.
    public class AiAssistantForm : XtraForm, ICommandPage, IThemeAware
    {
        private readonly IAssistantService assistant = new AiAssistantService();
        private readonly AssistantContextService context = new();
        private readonly VerifiedAnswerService verified = new();
        private readonly SnapshotService snapshots = new();
        private readonly List<AssistantMessage> history = new();

        private readonly ChatView chat = new();
        private readonly HtmlView insights = new();
        private readonly MemoEdit input = new();
        private readonly ActionButton send = new() { Text = "Gönder", Tag = "primary" };
        private readonly FlowLayoutPanel chips = new()
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true, Padding = new Padding(0, 8, 0, 4), BackColor = Color.Transparent
        };
        private readonly System.Windows.Forms.Timer typing = new() { Interval = 450 };

        private HealthResult? model;
        private DataSnapshot? data;
        private long? lastMilliseconds;
        private string lastSource = "";
        private int computedCount;
        private int modelCount;
        private int dots;
        private bool busy;
        private CancellationTokenSource? pending;      // süren model isteği (iptal edilebilir)

        private static readonly string[] Examples =
        {
            "Kaç adet İHA kayıtlı?",
            "Kaç görev tamamlanmadı?",
            "Hangi görevler beklemede?",
            "Bakımdaki İHA'lar hangileri?",
            "Toplam uçuş süresi nedir?",
            "Son uçuş kayıtlarını göster.",
            "Filonun durumunu kısaca değerlendir."
        };

        private const string Greeting =
            "Merhaba! İHA, görev, uçuş ve günlük kayıtlarınız hakkında soru sorabilirsiniz.\n\n" +
            "- Sayım ve liste soruları **veritabanından hesaplanır**.\n" +
            "- Yorum isteyen sorular yerel **Qwen 2.5 (3B)** modeline gönderilir.";

        public IReadOnlyList<PageCommand> Commands { get; }
        public event EventHandler? CommandStateChanged;

        public AiAssistantForm()
        {
            Commands = new List<PageCommand>
            {
                new("Sohbet", "Soruyu Gönder", AppIcons.Send, () => _ = AskAsync(input.Text.Trim()))
                    { Hint = "Yazdığınız soruyu asistana iletir.", CanExecute = () => !busy },
                new("Sohbet", "İsteği İptal Et", AppIcons.Delete, CancelRequest)
                    { Hint = "Yanıtı beklenen yapay zekâ isteğini durdurur.", CanExecute = () => busy },
                new("Sohbet", "Sohbeti Temizle", AppIcons.Clear, ClearChat)
                    { Hint = "Ekrandaki konuşmayı siler; kayıtlar etkilenmez.", CanExecute = () => !busy },
                new("Durum", "Bağlantıyı Denetle", AppIcons.Refresh, () => _ = RefreshInsightsAsync())
                    { Hint = "Ollama ve veritabanı bilgilerini yeniden okur." }
            };

            Text = "Yapay Zekâ Asistanı";
            Padding = new Padding(UiKit.Scale(14), UiKit.Scale(10), UiKit.Scale(14), UiKit.Scale(10));

            foreach (string example in Examples)
            {
                ActionButton chip = new() { Text = example, Tag = "secondary" };
                chip.Size = new Size(TextRenderer.MeasureText(example, AppFonts.Body(9F)).Width + UiKit.Scale(26), UiKit.Scale(32));
                chip.Margin = new Padding(0, 0, UiKit.Scale(8), UiKit.Scale(8));
                chip.Click += async (sender, e) => await AskAsync(example);
                chips.Controls.Add(chip);
            }

            input.Properties.NullValuePrompt = "Sorunuzu yazın... (Enter gönderir, Shift+Enter yeni satır)";
            input.Properties.ScrollBars = ScrollBars.None;
            input.Dock = DockStyle.Fill;
            input.KeyDown += (sender, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift)
                {
                    e.SuppressKeyPress = e.Handled = true;
                    _ = AskAsync(input.Text.Trim());
                }
            };
            send.Dock = DockStyle.Right;
            send.Width = UiKit.Scale(124);
            send.Click += async (sender, e) =>
            {
                if (busy) CancelRequest();      // beklerken düğme "İptal Et" olur
                else await AskAsync(input.Text.Trim());
            };

            Panel inputRow = new() { Dock = DockStyle.Bottom, Height = UiKit.Scale(58), Padding = new Padding(0, UiKit.Scale(8), 0, 0) };
            inputRow.Controls.Add(input);
            inputRow.Controls.Add(new Panel { Dock = DockStyle.Right, Width = UiKit.Scale(10) });
            inputRow.Controls.Add(send);

            CardPanel chatCard = new("Sohbet", chat) { Note = "Sayısal sorular veritabanından hesaplanır" };
            Panel left = new() { Dock = DockStyle.Fill };
            left.Controls.Add(chatCard);
            left.Controls.Add(chips);
            left.Controls.Add(inputRow);

            CardPanel side = new("Asistan Durumu", insights)
            {
                Dock = DockStyle.Right, Width = UiKit.Scale(300), Note = "Gerçek ölçümler"
            };
            Controls.Add(left);
            Controls.Add(new Panel { Dock = DockStyle.Right, Width = UiKit.Scale(12) });
            Controls.Add(side);
            Resize += (sender, e) => side.Visible = Width >= UiKit.Scale(860);

            typing.Tick += (sender, e) => { dots = (dots + 1) % 4; Render(); };
            Add("assistant", Greeting);
            ApplyColors();
            Load += async (sender, e) => await RefreshInsightsAsync();
            FormClosed += (sender, e) =>
            {
                pending?.Cancel();      // sayfa kapanınca bekleyen istek bırakılmaz
                typing.Dispose();
            };
        }

        public void ApplyTheme(bool dark)
        {
            ApplyColors();
            Render();
            ShowInsights();
        }

        private void ApplyColors()
        {
            BackColor = UiTheme.Workspace;
            UiTheme.ConfigureInput(input);
            input.Properties.Appearance.Font = AppFonts.Body(10F);
            UiTheme.ConfigureButton(send, "primary");
            send.ImageOptions.SvgImage = AppIcons.Get(AppIcons.Send, Color.White);
            foreach (ActionButton chip in chips.Controls.OfType<ActionButton>())
            {
                UiTheme.ConfigureButton(chip);
                chip.Appearance.Font = AppFonts.Body(9F);
                // Genişlik çizimde kullanılan yazı tipiyle ölçülür; uzun soru da kesilmez.
                chip.Width = TextRenderer.MeasureText(chip.Text, chip.Appearance.Font).Width + UiKit.Scale(44);
                chip.ToolTip = chip.Text;
            }
        }

        // Model bağlantısı ve kayıt sayıları gerçekten okunur; tahmin yazılmaz.
        private async Task RefreshInsightsAsync()
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(8));
            Task<HealthResult> check = new OllamaModelCheck().CheckAsync(timeout.Token);
            try
            {
                data = await Task.Run(() => snapshots.Load());
            }
            catch (Exception exception)
            {
                SessionJournal.Error(ErrorMessages.From(exception));
            }
            model = await check;
            if (!IsDisposed)
                ShowInsights();
        }

        private void ShowInsights() => insights.Show(() =>
        {
            StringBuilder html = new("<div class='page'>");
            StatusKind kind = model == null ? StatusKind.Neutral : model.IsHealthy ? StatusKind.Good : StatusKind.Critical;
            html.Append($"<div class='summary'><div class='row between'><b>{Html.Text(AssistantSettings.Model)}</b>")
                .Append(Html.Badge(model == null ? "Denetleniyor" : model.IsHealthy ? "Bağlı" : "Bağlantı yok", kind))
                .Append($"</div><div class='muted' style='margin-top: 4px;'>Ollama · yerel sunucu ({Html.Text(AssistantSettings.Url.Authority)})</div>");
            if (model != null && !model.IsHealthy)
                html.Append($"<div class='muted' style='margin-top: 6px;'>{Html.Text(model.Message)}</div>");
            html.Append("</div>");

            html.Append("<div style='margin-top: 12px;'><b>Bu oturum</b></div>")
                .Append(Html.Field("Son yanıt süresi", lastMilliseconds is long ms ? $"{ms / 1000.0:0.0} sn" : "Henüz soru yok"))
                .Append(Html.Field("Son yanıt kaynağı", lastSource.Length == 0 ? "—" : lastSource))
                .Append(Html.Field("Veritabanından", $"{computedCount} yanıt"))
                .Append(Html.Field("Model yorumu", $"{modelCount} yanıt"));

            html.Append("<div style='margin-top: 12px;'><b>Asistanın gördüğü kayıtlar</b></div>");
            if (data == null)
                html.Append("<div class='muted' style='margin-top: 6px;'>Veritabanı okunamadı.</div>");
            else
                html.Append(Html.Field("İHA", $"{data.Drones.Count}"))
                    .Append(Html.Field("Görev", $"{data.Missions.Count} ({Statistics.IncompleteMissions(data)} tamamlanmadı)"))
                    .Append(Html.Field("Uçuş", $"{data.Flights.Count}"))
                    .Append(Html.Field("Günlük olayı", $"{data.Logs.Count}"));

            html.Append("<div style='margin-top: 12px;'><b>Kısayollar</b></div>")
                .Append(Html.Field("Gönder", "Enter"))
                .Append(Html.Field("Yeni satır", "Shift + Enter"));
            return html.Append("</div>").ToString();
        });

        private void SetBusy(bool value)
        {
            busy = value;
            send.Enabled = true;
            send.Text = value ? "İptal Et" : "Gönder";
            input.Properties.ReadOnly = value;
            if (value) typing.Start(); else typing.Stop();
            dots = 0;
            Render();
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void CancelRequest()
        {
            try { pending?.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        private void ClearChat()
        {
            history.Clear();
            Add("assistant", Greeting);
        }

        private async Task AskAsync(string question)
        {
            if (busy)
                return;
            if (string.IsNullOrWhiteSpace(question))
            {
                input.Focus();
                return;
            }

            input.Text = "";
            Add("user", question);
            SetBusy(true);
            Stopwatch watch = Stopwatch.StartNew();
            try
            {
                DataSnapshot snapshot = await Task.Run(() => snapshots.Load());     // 1) veri
                data = snapshot;
                if (verified.TryAnswer(question, snapshot, out string answer))      // 2) hesaplama
                {
                    Add("assistant", answer, source: "Veritabanından hesaplandı");
                    computedCount++;
                    lastSource = "Veritabanı";
                }
                else
                {
                    pending = new CancellationTokenSource();
                    string reply = await assistant.GetAnswerAsync(                  // 3) yapay zekâ
                        question, context.BuildContext(snapshot), pending.Token);
                    Add("assistant", reply, source: "Yapay zekâ yorumu · sayıları tablolardan doğrulayın");
                    modelCount++;
                    lastSource = "Qwen modeli";
                }
                lastMilliseconds = watch.ElapsedMilliseconds;
            }
            catch (HttpRequestException)
            {
                Add("assistant", "Ollama'ya ulaşılamadı. Ollama uygulamasını başlatıp tekrar deneyin.", true);
            }
            catch (OperationCanceledException) when (pending?.IsCancellationRequested == true)
            {
                Add("assistant", "İstek iptal edildi.", true);
            }
            catch (OperationCanceledException)
            {
                Add("assistant", $"Model {AiAssistantService.RequestTimeout.TotalSeconds:0} saniye içinde yanıt vermedi. Lütfen tekrar deneyin.", true);
            }
            catch (Exception exception)
            {
                Add("assistant", ErrorMessages.From(exception), true);
            }
            finally
            {
                pending?.Dispose();
                pending = null;
                if (!IsDisposed)
                {
                    SetBusy(false);
                    ShowInsights();
                    input.Focus();
                }
            }
        }

        private void Add(string role, string content, bool isError = false, string source = "")
        {
            if (IsDisposed)
                return;     // kullanıcı yanıt beklerken sayfayı kapatmış olabilir
            history.Add(new AssistantMessage { Role = role, Content = content, IsError = isError, Source = source });
            Render();
        }

        private void Render()
        {
            StringBuilder html = new("<div class='chat'>");
            foreach (AssistantMessage message in history)
            {
                if (message.Role == "user")
                {
                    html.Append($"<div class='right'><div class='user'>{Html.Text(message.Content)}</div></div>");
                    continue;
                }
                string css = message.IsError ? "bot error" : "bot";
                html.Append("<div class='left'><div class='avatar'>AI</div>")
                    .Append($"<div class='{css}'>{Markdown(message.Content)}");
                if (message.Source.Length > 0)
                    html.Append($"<div class='source'>{Html.Text(message.Source)}</div>");
                html.Append("</div></div>");
            }
            if (busy)
                html.Append("<div class='left'><div class='avatar'>AI</div><div class='bot typing'>")
                    .Append($"Yanıt hazırlanıyor{new string('.', dots)}</div></div>");
            chat.Show(html.Append("</div>").ToString());
        }

        // Model yanıtındaki sade Markdown: başlık, madde, kalın yazı.
        private static string Markdown(string text)
        {
            StringBuilder html = new();
            foreach (string raw in text.ReplaceLineEndings("\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.Length == 0)
                {
                    html.Append("<div class='gap'></div>");
                    continue;
                }
                Match bullet = Regex.Match(line, @"^\s*([-*•]|\d+[.)])\s+(.*)$");
                if (line.StartsWith('#'))
                    html.Append($"<div class='heading'>{Inline(line.TrimStart('#', ' '))}</div>");
                else if (bullet.Success)
                {
                    string mark = char.IsDigit(bullet.Groups[1].Value[0]) ? bullet.Groups[1].Value : "•";
                    html.Append($"<div class='item'><div class='mark'>{Html.Text(mark)}</div><div class='itemtext'>{Inline(bullet.Groups[2].Value)}</div></div>");
                }
                else
                    html.Append($"<div class='line'>{Inline(line)}</div>");
            }
            return html.ToString();
        }

        private static string Inline(string text) =>
            Regex.Replace(Html.Text(text), @"\*\*(.+?)\*\*", "<b>$1</b>");
    }

    // Kaydırılabilir sohbet alanı: HTML içeriğin yüksekliği hesaplanır, en alta inilir.
    internal sealed class ChatView : XtraScrollableControl, IThemeAware
    {
        private const string Styles = """
            .chat { display: flex; flex-direction: column; padding: 4px 6px 10px 6px; font-size: 13px; color: %text%; }
            .left { display: flex; flex-direction: row; align-items: flex-start; margin: 6px 60px 6px 0px; }
            .right { display: flex; flex-direction: row; justify-content: flex-end; margin: 6px 0px 6px 80px; }
            .avatar { width: 30px; min-width: 30px; height: 30px; border-radius: 15px; margin-right: 10px; margin-top: 2px;
                      background-color: %infosoft%; color: %cyan%; font-weight: bold; font-size: 11px; text-align: center; padding-top: 7px; }
            .user { background-color: #1F5FD6; color: #FFFFFF; padding: 10px 14px; border-radius: 14px; border: 1px solid #2E7BEF; }
            .bot { background-color: %raised%; border: 1px solid %border%; padding: 10px 14px; border-radius: 14px;
                   display: flex; flex-direction: column; }
            .error { border: 1px solid %critical%; color: %critical%; }
            .typing { color: %muted%; font-style: italic; }
            .heading { font-weight: bold; font-size: 14px; color: %cyan%; margin: 4px 0px 4px 0px; }
            .item { display: flex; flex-direction: row; margin: 2px 0px; }
            .mark { color: %cyan%; min-width: 18px; font-weight: bold; }
            .itemtext { flex-grow: 1; }
            .line { margin: 1px 0px; }
            .gap { height: 6px; }
            .source { margin-top: 8px; padding-top: 6px; border-top: 1px solid %border%; color: %muted%; font-size: 11px; }
            """;

        private readonly HtmlView html = new() { Dock = DockStyle.None, AutoScroll = false, AllowContentSelection = DevExpress.Utils.DefaultBoolean.True };
        private string body = "";

        public ChatView()
        {
            Dock = DockStyle.Fill;
            AutoScroll = true;
            Controls.Add(html);
            Resize += (sender, e) => Arrange(false);
            ApplyTheme(UiTheme.IsDark);
        }

        public void Show(string content)
        {
            body = content;
            html.Show(() => body, Styles.Replace("%cyan%", ColorTranslator.ToHtml(UiTheme.Cyan)));
            Arrange(true);
        }

        public void ApplyTheme(bool dark)
        {
            Appearance.BackColor = BackColor = UiTheme.SurfaceDark;
            Appearance.Options.UseBackColor = true;
            if (body.Length > 0)
                Show(body);
        }

        // İçerik yüksekliği ölçülür; yeni mesajda en alta kaydırılır.
        private void Arrange(bool scrollToEnd)
        {
            int width = Math.Max(100, ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2);
            html.Width = width;
            html.Location = new Point(0, AutoScrollPosition.Y);
            html.ForceInitialize();
            html.Refresh();          // ölçüm, şablon yerleştirildikten sonra doğrudur
            int height = Math.Max(ClientSize.Height, html.GetContentSize().Height + 8);
            html.Height = height;
            if (scrollToEnd && IsHandleCreated)
                BeginInvoke(() =>
                {
                    if (!IsDisposed)
                        AutoScrollPosition = new Point(0, html.Height);   // yerleşim bitince en alta
                });
        }
    }
}
