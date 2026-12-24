using System.Text;

namespace DroneMissionManager.Services;

// Geliştirici için yerel hata günlüğü: %LOCALAPPDATA%\DroneMissionManager\logs\app-yyyyMMdd.log.
// Kullanıcıya teknik ayrıntı gösterilmez; ayrıntı (tür, ileti, yığın) yalnızca bu dosyaya yazılır.
// Parola, doğrulama kodu, parola özeti veya bağlantı dizesi buraya yazılmamalıdır: çağıranlar
// yalnızca istisnayı ve kısa bir bağlam metni verir. 14 günden eski dosyalar silinir.
public static class AppLog
{
    private static readonly object Gate = new();
    private static bool cleaned;

    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroneMissionManager", "logs");

    public static string CurrentFile => Path.Combine(Folder, $"app-{DateTime.Now:yyyyMMdd}.log");

    public static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(CurrentFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {Clean(message)}{Environment.NewLine}", Encoding.UTF8);
                if (!cleaned)
                {
                    cleaned = true;
                    foreach (FileInfo old in new DirectoryInfo(Folder).GetFiles("app-*.log")
                                 .Where(file => file.LastWriteTime < DateTime.Now.AddDays(-14)))
                        old.Delete();
                }
            }
        }
        catch (Exception exception)
        {
            // Günlük yazılamıyor diye uygulama durmaz.
            System.Diagnostics.Debug.WriteLine(exception);
        }
    }

    public static void Error(Exception exception, string context) =>
        Write("ERROR", $"{context}: {Describe(exception)}");

    // Tür ve ileti zinciri + yığın. Bağlantı dizesi gibi değerler istisna iletilerinde bulunmaz;
    // yine de "Password=" geçen parçalar maskelenir.
    public static string Describe(Exception exception)
    {
        StringBuilder text = new();
        for (Exception? e = exception; e != null; e = e.InnerException)
            text.Append(e.GetType().Name).Append(": ").Append(e.Message).Append(" | ");
        text.Append(exception.StackTrace?.Replace(Environment.NewLine, " ⏎ "));
        return text.ToString();
    }

    private static string Clean(string message) =>
        System.Text.RegularExpressions.Regex.Replace(message, @"(?i)(password|pwd)\s*=\s*[^;\s]*", "$1=***");
}
