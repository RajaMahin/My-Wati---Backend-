namespace Wanotifier_Backend.Services;

public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
}

public class ValidationFailedException : Exception
{
    public IReadOnlyList<string> Errors { get; }

    public ValidationFailedException(IReadOnlyList<string> errors)
        : base("Validation failed: " + string.Join("; ", errors))
    {
        Errors = errors;
    }

    public ValidationFailedException(string error) : this(new[] { error }) { }
}
