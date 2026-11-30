using System.Text;
using System.Text.RegularExpressions;

namespace HairFlow.Services;

public sealed partial class PasswordVerifier
{
    // No migración, rehash ni fallback a texto plano. Costes mayores requieren revisión explícita.
    [GeneratedRegex(@"^\$2[aby]\$(0[4-9]|1[0-6])\$[./A-Za-z0-9]{53}$")]
    private static partial Regex BcryptFormat();
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString(), 12);

    public bool Verify(string password, string? hash)
    {
        if (string.IsNullOrEmpty(password) || Encoding.UTF8.GetByteCount(password) > 72) return false;
        bool supported = hash is not null && BcryptFormat().IsMatch(hash);
        try { return BCrypt.Net.BCrypt.Verify(password, supported ? hash! : DummyHash) && supported; }
        catch (BCrypt.Net.SaltParseException) { return false; }
        catch (ArgumentException) { return false; }
    }
}
