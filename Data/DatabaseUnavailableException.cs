namespace HairFlow.Data;

public sealed class DatabaseUnavailableException : Exception
{
    public DatabaseUnavailableException() : base("Configure ConnectionStrings:HairFlow mediante User Secrets.") { }
}
