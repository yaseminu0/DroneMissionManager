using DroneMissionManager.Common;
using DroneMissionManager.Data;
using DroneMissionManager.Models;
using DroneMissionManager.Security;

namespace DroneMissionManager.Repositories
{
    public class UserRepository : RepositoryBase<User>
    {
        protected override AppArea Area => AppArea.Users;

        protected override IQueryable<User> Query(AppDbContext db) => db.Users.OrderBy(u => u.Id);

        protected override void CopyValues(User source, User target)
        {
            target.Username = source.Username;
            target.FullName = source.FullName;
            target.Email = source.Email;
            target.Role = source.Role;
            target.IsActive = source.IsActive;
            target.PasswordHash = source.PasswordHash;
        }

        // Sistem yöneticisiz kalmamalıdır.
        protected override void EnsureCanSave(AppDbContext db, User user)
        {
            bool staysAdmin = user is { IsActive: true, Role: User.Admin };
            if (user.Id == UserSession.Current?.Id && !staysAdmin)
                throw new BusinessRuleException("Kendi yönetici yetkinizi kaldıramaz ve hesabınızı kapatamazsınız.");
            if (!staysAdmin && !db.Users.Any(u => u.Id != user.Id && u.IsActive && u.Role == User.Admin))
                throw new BusinessRuleException("En az bir etkin yönetici kalmalıdır.");
        }

        protected override void EnsureCanDelete(AppDbContext db, User user) =>
            throw new BusinessRuleException("Kullanıcılar silinmez, devre dışı bırakılır.");
    }
}
