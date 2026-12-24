namespace MediCareLocal.Infrastructure.Messaging;

public sealed class RabbitOptions
{
    public const string Section = "Rabbit";

    public string Uri { get; set; } = "";

    internal bool HasValidUri() =>
        System.Uri.TryCreate(Uri, UriKind.Absolute, out var uri) && uri.Scheme is "amqp" or "amqps";
}
