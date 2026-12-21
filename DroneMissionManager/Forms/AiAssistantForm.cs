using DevExpress.XtraEditors;
using System.Net.Http;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Services;
using DroneMissionManager.Services.Assistant;

namespace DroneMissionManager.Forms
{
    public class AiAssistantForm : XtraForm
    {
        private readonly IAssistantService assistant = new AiAssistantService();
        private readonly AssistantContextService context = new();
        private readonly VerifiedAnswerService verified = new();
        private readonly SnapshotService snapshots = new();
        private readonly List<AssistantMessage> history = new();

        private readonly MemoEdit conversation = new() { Dock = DockStyle.Fill };
        private readonly MemoEdit input = new() { Dock = DockStyle.Bottom, Height = 70 };
        private readonly SimpleButton send = new() { Text = "Gönder", Dock = DockStyle.Bottom, Height = 40 };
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

        public AiAssistantForm()
        {
            Text = "Yapay Zekâ Asistanı";
            BackColor = UiTheme.Navy900;
            Padding = new Padding(18, 12, 18, 12);

            FlowLayoutPanel examples = new()
            {
                Dock = DockStyle.Top,
                Height = 112,
                Padding = new Padding(8, 6, 8, 6),
                BackColor = UiTheme.SurfaceDarkElevated,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };
            foreach (string example in Examples)
            {
                SimpleButton button = new()
                {
                    Text = example,
                    ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple
                };
                button.Width = 220;
                button.Height = 44;
                button.Margin = new Padding(4);
                button.Appearance.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                button.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
                button.Appearance.Options.UseTextOptions = true;
                button.Appearance.BackColor = UiTheme.SurfaceDarkHover;
                button.Appearance.ForeColor = UiTheme.TextPrimaryDark;
                button.Appearance.BorderColor = UiTheme.BorderDark;
                button.Appearance.Options.UseBackColor = true;
                button.Appearance.Options.UseForeColor = true;
                button.Appearance.Options.UseBorderColor = true;
                button.Appearance.Options.UseFont = true;
                button.Click += async (sender, e) => await AskAsync(example);
                examples.Controls.Add(button);
            }

            conversation.Properties.ReadOnly = true;
            conversation.Properties.Appearance.BackColor = UiTheme.SurfaceDark;
            conversation.Properties.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            conversation.Properties.Appearance.Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            conversation.Properties.Appearance.Options.UseBackColor = true;
            conversation.Properties.Appearance.Options.UseForeColor = true;
            conversation.Properties.Appearance.Options.UseFont = true;
            conversation.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;

            input.Properties.NullValuePrompt = "Sorunuzu buraya yazın...";
            input.Properties.Appearance.BackColor = UiTheme.SurfaceDarkElevated;
            input.Properties.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            input.Properties.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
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

            send.Text = "Gönder";
            send.Height = 42;
            send.Appearance.BackColor = UiTheme.Blue600;
            send.Appearance.ForeColor = UiTheme.TextPrimaryDark;
            send.Appearance.BorderColor = UiTheme.Blue600;
            send.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            send.Appearance.Options.UseBackColor = true;
            send.Appearance.Options.UseForeColor = true;
            send.Appearance.Options.UseBorderColor = true;
            send.Appearance.Options.UseFont = true;
            send.ButtonStyle = DevExpress.XtraEditors.Controls.BorderStyles.Simple;
            send.Click += async (sender, e) => await AskAsync(input.Text.Trim());

            // Eklenme sırası yerleşimi belirler.
            Controls.Add(conversation);
            Controls.Add(examples);
            Controls.Add(input);
            Controls.Add(send);
            Controls.Add(status);

            Add("assistant", "Merhaba! İHA, görev, uçuş ve günlük kayıtlarınız hakkında soru sorabilirsiniz.");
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

            send.Enabled = false;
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
                    send.Enabled = true;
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

            conversation.SelectionStart = conversation.Text.Length;
            conversation.ScrollToCaret();
        }
    }
}
