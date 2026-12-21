using DevExpress.XtraEditors;
using System.Net.Http;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Assistant;

namespace DroneMissionManager.Forms
{
    public class AiAssistantForm : XtraForm, ICommandPage
    {
        private readonly IAssistantService assistant = new AiAssistantService();
        private readonly AssistantContextService context = new();
        private readonly VerifiedAnswerService verified = new();
        private readonly SnapshotService snapshots = new();
        private readonly List<AssistantMessage> history = new();

        private readonly MemoEdit conversation = new() { Dock = DockStyle.Fill };
        private readonly MemoEdit input = new() { Dock = DockStyle.Bottom, Height = 70 };
        private readonly SimpleButton send = UiKit.CreateButton("Gönder", () => { }, "primary");
        private readonly LabelControl status = new() { Dock = DockStyle.Bottom };

        private static readonly string[] Examples =
        {
            "Kaç adet İHA kayıtlı?",
            "Tamamlanan görev sayısı kaç?",
            "En son görev hangisi?",
            "Toplam uçuş süresi nedir?",
            "Hangi görevler beklemede?",
            "Son uçuş kayıtlarını göster.",
            "Kayıtları değerlendirip kısa bir genel özet yaz."
        };

        private const string Greeting =
            "Merhaba! İHA, görev, uçuş ve günlük kayıtlarınız hakkında soru sorabilirsiniz.";

        public IReadOnlyList<PageCommand> Commands { get; }
        public event EventHandler? CommandStateChanged;

        public AiAssistantForm()
        {
            Commands = new List<PageCommand>
            {
                new("Sohbet", "Soruyu Gönder", AppIcons.Next, () => send.PerformClick())
                    { Hint = "Yazdığınız soruyu asistana iletir.", CanExecute = () => send.Enabled },
                new("Sohbet", "Sohbeti Temizle", AppIcons.Clear, ClearChat)
                    { Hint = "Ekrandaki konuşmayı siler; kayıtlar etkilenmez.", CanExecute = () => send.Enabled }
            };

            Text = "Yapay Zekâ Asistanı";
            BackColor = UiTheme.Navy900;
            Padding = new Padding(18, 12, 18, 12);

            FlowLayoutPanel examples = new()
            {
                Dock = DockStyle.Top,
                AutoSize = true,          // düğmeler kaç satır tutarsa o kadar yer açılır
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 6, 8, 6),
                BackColor = UiTheme.Workspace,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };
            foreach (string example in Examples)
            {
                SimpleButton button = UiKit.CreateButton(example, () => { });
                button.Width = TextRenderer.MeasureText(example, UiTheme.FamilyMedium).Width + 24;
                button.Margin = new Padding(4);
                button.Click += async (sender, e) => await AskAsync(example);
                examples.Controls.Add(button);
            }

            conversation.Properties.ReadOnly = true;
            conversation.Properties.Appearance.BackColor = UiTheme.SurfaceDark;
            conversation.Properties.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            conversation.Properties.Appearance.Font = AppFonts.Body(10F, FontStyle.Regular);
            conversation.Properties.Appearance.Options.UseBackColor = true;
            conversation.Properties.Appearance.Options.UseForeColor = true;
            conversation.Properties.Appearance.Options.UseFont = true;
            conversation.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;

            input.Properties.NullValuePrompt = "Sorunuzu buraya yazın...";
            input.Properties.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
            input.Properties.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            input.Properties.Appearance.Font = AppFonts.Body(9.5F, FontStyle.Regular);
            input.Properties.Appearance.Options.UseBackColor = true;
            input.Properties.Appearance.Options.UseForeColor = true;
            input.Properties.Appearance.Options.UseFont = true;
            input.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;
            input.Height = 74;

            status.Text = "Yerel model: Qwen 2.5 3B (Ollama)";
            status.Dock = DockStyle.Bottom;
            status.Height = 28;
            status.Padding = new Padding(8, 6, 8, 2);
            UiTheme.ConfigureLabel(status, 8.5F, FontStyle.Bold, UiTheme.TextSecondaryDark);

            send.Click += async (sender, e) => await AskAsync(input.Text.Trim());

            input.Dock = DockStyle.Fill;
            input.Properties.ScrollBars = ScrollBars.None;
            send.Dock = DockStyle.Right;
            Panel inputRow = new() { Dock = DockStyle.Bottom, Height = 64, Padding = new Padding(0, 10, 0, 0) };
            inputRow.Controls.Add(input);
            inputRow.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 10 });
            inputRow.Controls.Add(send);

            // Eklenme sırası yerleşimi belirler.
            Controls.Add(new CardPanel("Sohbet", conversation) { Note = "Sayısal sorular veritabanından hesaplanır" });
            Controls.Add(examples);
            Controls.Add(inputRow);
            Controls.Add(status);

            conversation.Resize += (sender, e) => UpdateScrollBar();
            Add("assistant", Greeting);
        }

        // Kaydırma çubuğu yalnızca konuşma alana sığmadığında görünür.
        private void UpdateScrollBar()
        {
            Size area = new(conversation.Width - UiKit.Scale(24), int.MaxValue);
            int height = TextRenderer.MeasureText(conversation.Text, conversation.Font, area,
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
            conversation.Properties.ScrollBars =
                height > conversation.Height - UiKit.Scale(16) ? ScrollBars.Vertical : ScrollBars.None;
        }

        private void SetBusy(bool busy)
        {
            send.Enabled = !busy;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ClearChat()
        {
            history.Clear();
            Add("assistant", Greeting);
        }

        private async Task AskAsync(string question)
        {
            if (string.IsNullOrWhiteSpace(question))
            {
                UiKit.ShowInfo("Lütfen bir soru yazın.");
                return;
            }

            if (!send.Enabled)
                return;

            SetBusy(true);
            input.Text = "";
            Add("user", question);

            try
            {
                status.Text = "Veritabanı okunuyor...";
                DataSnapshot data = snapshots.Load();                   // 1) veri

                if (verified.TryAnswer(question, data, out string answer)) // 2) hesaplama
                {
                    Add("assistant", answer + "\r\n(Kaynak: veritabanından hesaplandı)");
                }
                else
                {
                    status.Text = "Qwen yanıt hazırlıyor, bu biraz sürebilir...";
                    string reply = await assistant.GetAnswerAsync(       // 3) yapay zekâ
                        question, context.BuildContext(data));
                    Add("assistant", reply + "\r\n(Kaynak: yapay zekâ yorumu; sayıları tablolardan doğrulayın)");
                }
            }
            catch (HttpRequestException)
            {
                Add("assistant", "Ollama'ya ulaşılamadı. Ollama uygulamasını başlatıp tekrar deneyin.", true);
            }
            catch (TaskCanceledException)
            {
                Add("assistant", "Model zamanında yanıt vermedi. Lütfen tekrar deneyin.", true);
            }
            catch (Exception exception)
            {
                Add("assistant", ErrorMessages.From(exception), true);
            }
            finally
            {
                if (!IsDisposed)
                {
                    SetBusy(false);
                    status.Text = "Hazır.";
                }
            }
        }

        private void Add(string role, string content, bool isError = false)
        {
            // Kullanıcı yanıt beklerken sayfayı kapatmış olabilir.
            if (IsDisposed)
                return;

            history.Add(new AssistantMessage { Role = role, Content = content, IsError = isError });

            conversation.Text = string.Join("\r\n\r\n", history.Select(m =>
                (m.Role == "user" ? "SİZ" : m.IsError ? "HATA" : "ASİSTAN") + ":\r\n" +
                m.Content.ReplaceLineEndings("\r\n")));

            UpdateScrollBar();
            conversation.SelectionStart = conversation.Text.Length;
            conversation.ScrollToCaret();
        }
    }
}
