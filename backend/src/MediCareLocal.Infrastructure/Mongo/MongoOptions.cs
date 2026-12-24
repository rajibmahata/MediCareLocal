using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo;

public sealed class MongoOptions
{
    public const string Section = "Mongo";

    public string ConnectionString { get; set; } = "";

    public string Database { get; set; } = "";

    // The driver repeats the whole connection string, password included, in its own error.
    // This check runs first, so that a typing mistake never puts the password in a log.
    internal bool HasValidConnectionString()
    {
        try
        {
            _ = new MongoUrl(ConnectionString);
            return true;
        }
        catch (Exception e) when (e is MongoConfigurationException or ArgumentException or FormatException)
        {
            return false;
        }
    }
}
