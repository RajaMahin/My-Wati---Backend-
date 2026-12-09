using Microsoft.AspNetCore.DataProtection;

namespace Wanotifier_Backend.Services;

/// <summary>
/// Encrypts tenant secrets (access tokens, PINs) before they go into the database.
/// Uses ASP.NET Core Data Protection; keys are persisted by Program.cs.
/// </summary>
public interface ISecretProtector
{
    string Protect(string plain);
    string Unprotect(string protectedValue);
}

public class SecretProtector : ISecretProtector
{
    private readonly IDataProtector _protector;

    public SecretProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("Wanotifier.WhatsApp.Secrets.v1");
    }

    public string Protect(string plain) => _protector.Protect(plain);
    public string Unprotect(string protectedValue) => _protector.Unprotect(protectedValue);
}
