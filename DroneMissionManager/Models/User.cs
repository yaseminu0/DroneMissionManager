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

        // Hesap bazlı giriş kilidi: hatalı denemeler hesabın kendisinde sayılır, uygulama
        // yeniden başlasa da kilit korunur. Bir hesabın kilidi diğer kullanıcıları etkilemez.
        public int FailedLoginCount { get; set; }
        public DateTime? LockoutEnd { get; set; }

        // Yönetici parola verdiğinde kullanıcı ilk girişte kendi parolasını belirlemek zorundadır.
        public bool MustChangePassword { get; set; }

        // Uçuş yapabilen roller: operatör (pilot) ve yönetici.
        public bool CanPilot => IsActive && Role is Operator or Admin;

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
            // Düzenlemede boş özet "parola değişmedi" demektir; yalnızca yeni kayıtta zorunludur.
            Require(Id != 0 || PasswordHash.Length > 0, "Yeni kullanıcı için parola belirleyin.");
        }
    }
}
