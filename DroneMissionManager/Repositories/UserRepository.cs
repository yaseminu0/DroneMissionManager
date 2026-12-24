using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;
using Microsoft.EntityFrameworkCore;

namespace DroneMissionManager.Repositories
{
    public class UserRepository : RepositoryBase<User>
    {
        protected override AppArea Area => AppArea.Users;

        protected override IQueryable<User> Query(AppDbContext db) => db.Users.OrderBy(u => u.Id);

        // Parola özeti arayüze hiç gitmez.
        protected override User Prepare(User user)
        {
            user.PasswordHash = "";
            return user;
        }

        // Boş PasswordHash = "parola değişmedi": kayıtlı özet korunur (eski özetin geri
        // yazılması sorunu böylece oluşamaz). Yönetici parola verdiyse kullanıcı ilk girişte
        // kendi parolasını belirlemek zorundadır ve hesabın giriş kilidi kalkar.
        protected override void CopyValues(User source, User target)
        {
            target.Username = source.Username;
            target.FullName = source.FullName;
            target.Email = source.Email;
            target.Role = source.Role;
            target.IsActive = source.IsActive;
            if (source.PasswordHash.Length > 0)
            {
                target.PasswordHash = source.PasswordHash;
                target.MustChangePassword = target.Id != UserSession.Current?.Id;
                target.FailedLoginCount = 0;
                target.LockoutEnd = null;
            }
        }

        protected override void BeforeSave(AppDbContext db, User user, User? previous)
        {
            if (previous == null)
                user.MustChangePassword = true;      // yönetici tarafından açılan hesap
        }

        // Sistem yöneticisiz kalmamalıdır.
        protected override void EnsureCanSave(AppDbContext db, User user, User? previous)
        {
            bool staysAdmin = user is { IsActive: true, Role: User.Admin };
            if (user.Id == UserSession.Current?.Id && !staysAdmin)
                throw new BusinessRuleException("Kendi yönetici yetkinizi kaldıramaz ve hesabınızı kapatamazsınız.");
            if (!staysAdmin && !db.Users.Any(u => u.Id != user.Id && u.IsActive && u.Role == User.Admin))
                throw new BusinessRuleException("En az bir etkin yönetici kalmalıdır.");
        }

        protected override void EnsureCanDelete(AppDbContext db, User user) =>
            throw new BusinessRuleException("Kullanıcılar silinmez, devre dışı bırakılır.");

        // Kilitli hesabın kilidini yönetici açabilir.
        public void Unlock(int userId)
        {
            UserSession.DemandEdit(Area);
            using AppDbContext db = new();
            User user = db.Users.Find(userId) ?? throw new BusinessRuleException("Kullanıcı bulunamadı.");
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            Services.AuditService.Add(db, "Unlock", nameof(User), userId, $"{user.DisplayName}: giriş kilidi kaldırıldı");
            db.SaveChanges();
        }

        protected override string Describe(User user, User? previous = null)
        {
            List<string> changes = new();
            if (previous != null && previous.Role != user.Role)
                changes.Add($"rol {DisplayText.Translate(DisplayText.Roles, previous.Role)} → {DisplayText.Translate(DisplayText.Roles, user.Role)}");
            if (previous != null && previous.IsActive != user.IsActive)
                changes.Add(user.IsActive ? "etkinleştirildi" : "devre dışı bırakıldı");
            if (previous != null && previous.PasswordHash != user.PasswordHash)
                changes.Add("parola yönetici tarafından değiştirildi");
            return changes.Count == 0 ? user.DisplayName : $"{user.DisplayName}: {string.Join(", ", changes)}";
        }
    }
}
