using System.Text.Json;
using MediCareLocal.Domain;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;

namespace MediCareLocal.Infrastructure.Mongo;

/// <summary>
/// How our classes are stored, as in <c>docs/DATA_MODEL.md</c>: field names in camelCase, and enums
/// as text in UPPER_SNAKE_CASE, so <c>InProgress</c> is <c>IN_PROGRESS</c>. A language is <c>en</c>.
/// </summary>
internal static class MongoConventions
{
    private static readonly Lazy<bool> Registration = new(() =>
    {
        ConventionRegistry.Register(
            "MediCareLocal",
            new ConventionPack
            {
                new CamelCaseElementNameConvention(),
                new IgnoreExtraElementsConvention(true),
                new EnumAsText(),
            },
            type => type.FullName!.StartsWith("MediCareLocal.", StringComparison.Ordinal));
        return true;
    });

    public static void Register() => _ = Registration.Value;

    private sealed class EnumAsText : ConventionBase, IMemberMapConvention
    {
        public void Apply(BsonMemberMap memberMap)
        {
            var type = Nullable.GetUnderlyingType(memberMap.MemberType) ?? memberMap.MemberType;
            if (!type.IsEnum)
            {
                return;
            }

            var serializer = (IBsonSerializer)Activator.CreateInstance(typeof(EnumSerializer<>).MakeGenericType(type))!;
            memberMap.SetSerializer(
                type == memberMap.MemberType ? serializer : NullableSerializer.Create(serializer));
        }
    }

    private sealed class EnumSerializer<T> : StructSerializerBase<T>
        where T : struct, Enum
    {
        private static readonly JsonNamingPolicy Naming =
            typeof(T) == typeof(Locale) ? JsonNamingPolicy.CamelCase : JsonNamingPolicy.SnakeCaseUpper;

        private static readonly Dictionary<T, string> Texts =
            Enum.GetValues<T>().ToDictionary(value => value, value => Naming.ConvertName(value.ToString()));

        private static readonly Dictionary<string, T> Values = Texts.ToDictionary(pair => pair.Value, pair => pair.Key);

        public override void Serialize(BsonSerializationContext context, BsonSerializationArgs args, T value) =>
            context.Writer.WriteString(Texts[value]);

        public override T Deserialize(BsonDeserializationContext context, BsonDeserializationArgs args)
        {
            var text = context.Reader.ReadString();
            return Values.TryGetValue(text, out var value)
                ? value
                : throw new BsonSerializationException($"A stored value is not a known {typeof(T).Name}.");
        }
    }
}
