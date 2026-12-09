namespace DroneMissionManager.Common;

// Mesajı doğrudan kullanıcıya gösterilebilen hataların soyut temeli.
public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message) { }
}

public sealed class InputValidationException : DomainException
{
    public InputValidationException(string message) : base(message) { }
}

public sealed class BusinessRuleException : DomainException
{
    public BusinessRuleException(string message) : base(message) { }
}
