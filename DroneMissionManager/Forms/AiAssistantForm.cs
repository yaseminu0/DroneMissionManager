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
            Padding = new Padding(12);

            FlowLayoutPanel examples = new() { Dock = DockStyle.Top, AutoSize = true };
            foreach (string example in Examples)
            {
                SimpleButton button = new() { Text = example, Width = 300, Height = 30 };
                button.Click += async (sender, e) => await AskAsync(example);
                examples.Controls.Add(button);
            }

            conversation.Properties.ReadOnly = true;
            input.Properties.NullValuePrompt = "Sorunuzu buraya yazın...";
            status.Text = "Yerel model: Qwen 2.5 3B (Ollama)";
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
