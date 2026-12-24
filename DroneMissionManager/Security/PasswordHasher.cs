using System.Security.Cryptography;
using DroneMissionManager.Common;

namespace DroneMissionManager.Security;

// Parola hiçbir yerde düz metin olarak saklanmaz. Her kullanıcı için rastgele tuz
// üretilir ve PBKDF2 (SHA-256) özeti kaydedilir.
public static class PasswordHasher
{
    private const string Scheme = "PBKDF2";
    private const int Iterations = 210_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] key = Derive(password, salt, Iterations);
        return $"{Scheme}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string hash)
    {
        string[] parts = hash.Split('$');
        if (parts.Length != 4 || parts[0] != Scheme || !int.TryParse(parts[1], out int iterations))
            return false;

        byte[] expected, salt;
        try
        {
            expected = Convert.FromBase64String(parts[3]);
            salt = Convert.FromBase64String(parts[2]);
        }
        catch (FormatException)
        {
            return false;       // bozuk özet: giriş reddedilir, uygulama hata vermez
        }
        if (iterations < 1 || expected.Length != KeySize)
            return false;
        byte[] actual = Derive(password, salt, iterations);
        // Karşılaştırma süresi, kaç karakterin doğru olduğunu ele vermez.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    // Tek parola kuralı PasswordPolicy'dedir; bu yöntem geriye dönük uyumluluk için oraya yönlendirir.
    public static void EnsureStrong(string password) => PasswordPolicy.Ensure(password, password);

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, KeySize);
}
