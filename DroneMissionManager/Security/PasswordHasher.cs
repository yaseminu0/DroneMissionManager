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
    private const int MinimumLength = 8;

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

        byte[] expected = Convert.FromBase64String(parts[3]);
        byte[] actual = Derive(password, Convert.FromBase64String(parts[2]), iterations);
        // Karşılaştırma süresi, kaç karakterin doğru olduğunu ele vermez.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    public static void EnsureStrong(string password)
    {
        if (password.Length < MinimumLength || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new InputValidationException(
                $"Parola en az {MinimumLength} karakter olmalı, harf ve rakam içermelidir.");
    }

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, KeySize);
}
