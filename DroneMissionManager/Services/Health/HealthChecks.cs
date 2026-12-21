using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using Npgsql;

namespace DroneMissionManager.Services.Health
{
    public sealed record HealthResult(string Component, bool IsHealthy, string Message)
    {
        public string Status => IsHealthy ? "Çalışıyor" : "Sorun var";
    }

    public interface IHealthCheck
    {
        Task<HealthResult> CheckAsync(CancellationToken cancellationToken);
    }

    // Soyut sınıf: hata yönetimi burada, asıl kontrol alt sınıflarda.
    public abstract class HealthCheckBase : IHealthCheck
    {
        protected abstract string Component { get; }
        protected abstract string FailureMessage { get; }

        public async Task<HealthResult> CheckAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await RunAsync(cancellationToken);
            }
            catch (Exception exception)
            {
                Debug.WriteLine(exception);
                return Failure(FailureMessage);
            }
        }

        protected abstract Task<HealthResult> RunAsync(CancellationToken cancellationToken);

        protected HealthResult Success(string message) => new(Component, true, message);
        protected HealthResult Failure(string message) => new(Component, false, message);
    }

    public sealed class DatabaseHealthCheck : HealthCheckBase
    {
        private const string VariableName = "DRONE_DB_CONNECTION";

        // Ekranda gösterilecek sunucu bilgisi: "localhost:5435 · drone_mission_db". Parola gösterilmez.
        public static string? Endpoint
        {
            get
            {
                try
                {
                    string? text = Environment.GetEnvironmentVariable(VariableName) ??
                                   Environment.GetEnvironmentVariable(VariableName, EnvironmentVariableTarget.User);
                    if (string.IsNullOrWhiteSpace(text))
                        return null;
                    NpgsqlConnectionStringBuilder builder = new(text);
                    return $"{builder.Host}:{builder.Port} · {builder.Database}";
                }
                catch (ArgumentException)
                {
                    return null;
                }
            }
        }

        protected override string Component => "PostgreSQL veritabanı";
        protected override string FailureMessage =>
            "Bağlantı kurulamadı. PostgreSQL hizmetini ve ortam değişkenini kontrol edin.";

        protected override async Task<HealthResult> RunAsync(CancellationToken cancellationToken)
        {
            string? connectionString =
                Environment.GetEnvironmentVariable(VariableName) ??
                Environment.GetEnvironmentVariable(VariableName, EnvironmentVariableTarget.User);

            if (string.IsNullOrWhiteSpace(connectionString))
                return Failure($"{VariableName} ortam değişkeni tanımlı değil.");

            // Yalnızca bağlantı açılır; veri okunmaz veya değiştirilmez.
            await using NpgsqlConnection connection = new(connectionString);
            await connection.OpenAsync(cancellationToken);
            return Success("Bağlantı başarılı.");
        }
    }

    public abstract class OllamaCheckBase : HealthCheckBase
    {
        private static readonly HttpClient Client = new()
        {
            BaseAddress = new Uri("http://localhost:11434/"),
            Timeout = TimeSpan.FromSeconds(5)
        };

        protected override string FailureMessage =>
            "Ollama hizmetine ulaşılamadı. Ollama uygulamasını başlatın.";

        protected static async Task<List<string>> GetModelNamesAsync(CancellationToken cancellationToken)
        {
            string json = await Client.GetStringAsync("api/tags", cancellationToken);
            using JsonDocument document = JsonDocument.Parse(json);

            return document.RootElement.GetProperty("models")
                .EnumerateArray()
                .Select(model => model.GetProperty("name").GetString() ?? string.Empty)
                .ToList();
        }
    }

    public sealed class OllamaServiceCheck : OllamaCheckBase
    {
        protected override string Component => "Ollama hizmeti";

        protected override async Task<HealthResult> RunAsync(CancellationToken cancellationToken)
        {
            await GetModelNamesAsync(cancellationToken);
            return Success("Hizmet yanıt veriyor.");
        }
    }

    public sealed class OllamaModelCheck : OllamaCheckBase
    {
        private const string ModelName = "qwen2.5:3b";

        protected override string Component => "Yapay zekâ modeli";

        protected override async Task<HealthResult> RunAsync(CancellationToken cancellationToken)
        {
            List<string> models = await GetModelNamesAsync(cancellationToken);

            return models.Contains(ModelName, StringComparer.OrdinalIgnoreCase)
                ? Success($"{ModelName} yüklü.")
                : Failure($"{ModelName} bulunamadı. Komut: ollama pull {ModelName}");
        }
    }
}
