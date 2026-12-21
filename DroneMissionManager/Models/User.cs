using System.Net.Mail;
using DroneMissionManager.Common;

namespace DroneMissionManager.Models
{
    public class User : EntityBase
    {
        public const string Admin = "Admin";
        public const string Operator = "Operator";
        public const string Technician = "Technician";

        private string _username = "";
        private string _email = "";

        // Büyük/küçük harf farkı ikinci bir hesap oluşturmasın.
        public string Username
        {
            get => _username;
            set => _username = Normalize(value);
        }

        public string Email
        {
            get => _email;
            set => _email = Normalize(value);
        }

        public string FullName { get; set; } = "";
        public string PasswordHash { get; set; } = "";
        public string Role { get; set; } = Operator;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastLoginAt { get; set; }

        public override string DisplayName => $"{FullName} ({Username})";

        public static string Normalize(string? value) => (value ?? "").Trim().ToLowerInvariant();

        public override void Validate()
        {
            Require(Username.Length is >= 3 and <= 40 &&
                    Username.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'),
                "Kullanıcı adı 3-40 karakter olmalı; harf, rakam, nokta, tire ve alt çizgi içerebilir.");
            Require(!string.IsNullOrWhiteSpace(FullName), "Ad soyad boş olamaz.");
            Require(MailAddress.TryCreate(Email, out _), "Geçerli bir e-posta adresi yazın.");
            Require(DisplayText.Roles.ContainsKey(Role), "Geçerli bir rol seçin.");
            Require(PasswordHash.Length > 0, "Yeni kullanıcı için parola belirleyin.");
        }
    }
}
