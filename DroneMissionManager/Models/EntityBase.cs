using DroneMissionManager.Common;

namespace DroneMissionManager.Models;

public interface IValidatable
{
    // Hatalıysa InputValidationException fırlatır.
    void Validate();
}

// Tüm varlıkların ortak temeli. Veritabanında ayrı bir tablo değildir.
public abstract class EntityBase : IValidatable
{
    public int Id { get; set; }

    public abstract string DisplayName { get; }

    public abstract void Validate();

    protected static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InputValidationException(message);
    }
}
