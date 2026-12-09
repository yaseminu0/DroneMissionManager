
using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DroneMissionManager.Common;

namespace DroneMissionManager.Services
{
    public class AiAssistantService : IAssistantService
    {
        private static readonly HttpClient HttpClient = new HttpClient
        {
            BaseAddress = new Uri("http://localhost:11434/"),
            Timeout = TimeSpan.FromMinutes(3)
        };

        private const string ModelName = "qwen2.5:3b";

        public async Task<string> GetAnswerAsync(
            string question,
            string systemContext,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(question))
            {
                throw new ArgumentException("Soru boş olamaz.");
            }

            var requestBody = new
            {
                model = ModelName,
                stream = false,

                options = new
                {
                    num_predict = 450,
                    temperature = 0.1,
                    num_ctx = 8192
                },

                messages = new object[]
                {
                    new
                    {
                        role = "system",

                        content = """
                        Sen İHA Görev Yönetim Sistemi'nin yapay zekâ asistanısın.
                        - Her zaman yalnızca Türkçe cevap ver.
                        - Yalnızca sana verilen uygulama verilerini kullan.
                        - Sayıları "HESAPLANMIŞ ÖZET" bölümünden aynen al; kendin toplama yapma.
                        - Veride olmayan bir bilgi sorulursa "Bu bilgi kayıtlarda yok" de.
                        - Kayıt, tarih veya süre uydurma.
                        - Listelerde yalnızca son kayıtlar bulunabilir; bunu dikkate al.
                        - Gerçek uçuş, yönlendirme veya kontrol talimatı verme.
                        - Veritabanını değiştirdiğini iddia etme.
                        - Kısa ve düzenli cevap ver.
                        """
                    },

                    new
                    {
                        role = "user",

                        content = $"""
                        UYGULAMA VERİLERİ:
                        {systemContext}

                        KULLANICI SORUSU:
                        {question}

                        Lütfen yalnızca yukarıdaki verilere dayanarak,
                        Türkçe cevap ver.
                        """
                    }
                }
            };

            string json = JsonSerializer.Serialize(requestBody);

            using var requestContent = new StringContent(
                json,
                Encoding.UTF8,
                "application/json");

            using HttpResponseMessage response =
                await HttpClient.PostAsync("api/chat", requestContent, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new BusinessRuleException(
                    $"Ollama isteği reddetti (kod {(int)response.StatusCode}). " +
                    $"Modelin yüklü olduğunu kontrol edin: ollama pull {ModelName}");
            }

            string responseBody =
                await response.Content.ReadAsStringAsync(cancellationToken);

            using JsonDocument document =
                JsonDocument.Parse(responseBody);

            if (!document.RootElement.TryGetProperty(
                    "message", out JsonElement message) ||
                !message.TryGetProperty(
                    "content", out JsonElement answer))
            {
                throw new BusinessRuleException(
                    "Ollama yanıtı beklenen formatta değil.");
            }

            string? result = answer.GetString();

            if (string.IsNullOrWhiteSpace(result))
            {
                throw new BusinessRuleException(
                    "Ollama boş bir yanıt döndürdü.");
            }

            return result.Trim();
        }
    }
}
