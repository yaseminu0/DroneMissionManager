using DevExpress.XtraEditors;
using DroneMissionManager.Common;
using DroneMissionManager.Models;
using DroneMissionManager.Repositories;
using DroneMissionManager.Security;
using DroneMissionManager.Services;

namespace DroneMissionManager.Forms
{
    // Kullanıcı yönetimi (yalnızca yönetici). Kullanıcı silinmez; devre dışı bırakılır,
    // böylece geçmiş kayıtlarla bağı kopmaz.
    public class UserForm : CrudForm<User, UserRow>
    {
        private const string Account = "Hesap";
        private const string Security = "Parola ve Yetki";

        private readonly UserRepository users = new();
        private readonly TextEdit username = new();
        private readonly TextEdit fullName = new();
        private readonly TextEdit email = new();
        private readonly ComboBoxEdit role = UiKit.CreateCombo(DisplayText.Roles);
        private readonly CheckEdit active = new() { Text = "Hesap etkin (giriş yapabilir)" };
        private readonly TextEdit password = new();
        private readonly TextEdit repeat = new();

        public UserForm() : base(new UserRepository())
        {
            username.Properties.NullValuePrompt = "örn. operator1";
            email.Properties.NullValuePrompt = "ad@kurum.gov.tr";
            foreach (TextEdit edit in new[] { password, repeat })
                edit.Properties.UseSystemPasswordChar = true;
            password.Properties.NullValuePrompt = "En az 8 karakter, harf ve rakam";

            AddField(Account, "Kullanıcı Adı", username);
            AddField(Account, "Ad Soyad", fullName);
            AddField(Account, "E-posta", email);
            AddField(Security, "Rol", role);
            AddField(Security, "Durum", active);
            AddField(Security, "Yeni Parola (düzenlemede boş = değişmez)", password);
            AddField(Security, "Yeni Parola (tekrar)", repeat);
            Build();
        }

        protected override AppArea Area => AppArea.Users;
        protected override string DeleteCaption => "Etkinliği Değiştir";
        protected override string DeleteHint => "Seçili hesabı devre dışı bırakır veya yeniden etkinleştirir.";

        protected override EntityText Info => new("Kullanıcı",
            "Roller: Yönetici her işlemi yapar. Operatör görev, uçuş ve günlük kaydeder. Teknisyen İHA ve günlük kaydeder. " +
            "Kayıt silmek yalnızca yöneticiye açıktır.",
            AppIcons.Users, "Ayrıntıları görmek için bir kullanıcı seçin.");

        protected override IEnumerable<FilterPill<UserRow>> Pills => new FilterPill<UserRow>[]
        {
            new("Yönetici", row => row.Role == DisplayText.Roles[User.Admin], StatusKind.Info),
            new("Operatör", row => row.Role == DisplayText.Roles[User.Operator], StatusKind.Neutral),
            new("Teknisyen", row => row.Role == DisplayText.Roles[User.Technician], StatusKind.Neutral),
            new("Devre dışı", row => row.State == "Devre dışı", StatusKind.Critical)
        };

        protected override IEnumerable<ColumnSpec> ColumnSpecs => new ColumnSpec[]
        {
            new(nameof(UserRow.Id), "No"), new(nameof(UserRow.Username), "Kullanıcı Adı"),
            new(nameof(UserRow.FullName), "Ad Soyad"), new(nameof(UserRow.Email), "E-posta"),
            new(nameof(UserRow.Role), "Rol"), new(nameof(UserRow.State), "Durum"),
            new(nameof(UserRow.LastLogin), "Son Giriş", true)
        };

        protected override UserRow ToRow(User entity) => UserRow.From(entity);

        protected override RecordDetail Describe(User user)
        {
            UserRow row = UserRow.From(user);
            string Areas(Func<AppArea, bool> allowed) => string.Join(", ",
                Enum.GetValues<AppArea>().Where(allowed).Select(AreaName).DefaultIfEmpty("—"));
            return new(row.FullName, row.Username, row.State, new[]
            {
                ("Rol", row.Role), ("E-posta", row.Email),
                ("Kaydedebileceği", Areas(area => AccessPolicy.CanEdit(user.Role, area))),
                ("Silebileceği", Areas(area => AccessPolicy.CanDelete(user.Role, area))),
                ("Son giriş", row.LastLogin is DateTime last ? $"{last:dd.MM.yyyy HH:mm}" : "Henüz giriş yapmadı"),
                ("Oluşturulma", $"{user.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}")
            });
        }

        private static string AreaName(AppArea area) => area switch
        {
            AppArea.Drones => "İHA",
            AppArea.Missions => "Görev",
            AppArea.Flights => "Uçuş",
            AppArea.FlightLogs => "Günlük",
            _ => "Kullanıcı"
        };

        // Parola alanı boşsa düzenlemede kayıtlı parola korunur.
        protected override User ReadInputs()
        {
            string hash = Selected?.PasswordHash ?? "";
            if (password.Text.Length > 0 || Selected == null)
            {
                if (password.Text != repeat.Text)
                    throw new InputValidationException("Parolalar birbirini tutmuyor.");
                PasswordHasher.EnsureStrong(password.Text);
                hash = PasswordHasher.Hash(password.Text);
            }
            return new User
            {
                Username = username.Text,
                FullName = fullName.Text.Trim(),
                Email = email.Text,
                Role = UiKit.Selected<string>(role) ?? "",
                IsActive = active.Checked,
                PasswordHash = hash,
                CreatedAt = Selected?.CreatedAt ?? DateTime.UtcNow,
                LastLoginAt = Selected?.LastLoginAt
            };
        }

        protected override void ShowInputs(User user)
        {
            username.Text = user.Username;
            fullName.Text = user.FullName;
            email.Text = user.Email;
            UiKit.Select(role, user.Role);
            active.Checked = user.IsActive;
            password.Text = repeat.Text = "";
        }

        protected override void ClearInputs()
        {
            username.Text = fullName.Text = email.Text = password.Text = repeat.Text = "";
            UiKit.Select(role, User.Operator);
            active.Checked = true;
        }

        protected override string DeleteQuestion(User user) => user.IsActive
            ? $"{user.DisplayName} hesabı devre dışı bırakılsın mı? Kullanıcı artık giriş yapamaz; kayıtları korunur."
            : $"{user.DisplayName} hesabı yeniden etkinleştirilsin mi?";

        protected override void Remove(User user)
        {
            User copy = users.GetAll().FirstOrDefault(u => u.Id == user.Id) ?? throw new BusinessRuleException("Kullanıcı bulunamadı.");
            copy.IsActive = !copy.IsActive;
            users.Update(copy);
        }
    }
}
