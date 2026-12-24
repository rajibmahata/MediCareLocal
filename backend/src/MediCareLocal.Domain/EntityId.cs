using System.Security.Cryptography;

namespace MediCareLocal.Domain;

public static class EntityId
{
    private const int Bytes = 12;

    /// <summary>
    /// A new id in the form of an ObjectId. It is fully random: an ObjectId of the database driver
    /// counts up, so a person who gets one can guess the ids of others.
    /// </summary>
    public static string New() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(Bytes));
}
