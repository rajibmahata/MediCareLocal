namespace MediCareLocal.Application.Notifications;

/// <summary>
/// A finished message to one person. It holds personal data, so it is never logged, and never
/// put in the outbox or the queue. It is a class and not a record, because a record prints its values.
/// </summary>
public sealed class OutgoingMessage
{
    /// <summary>Phone number in E.164 form, such as +91 and ten digits, or an email address.</summary>
    public required string To { get; init; }

    /// <summary>Key of the template, such as <c>otp_code</c>.</summary>
    public required string Template { get; init; }

    /// <summary>Language of the text, such as <c>en</c>.</summary>
    public required string Locale { get; init; }

    /// <summary>Email only.</summary>
    public string? Subject { get; init; }

    public required string Text { get; init; }

    /// <summary>The text lets a person in, such as the link of an invitation. The fake sender does not store it in production.</summary>
    public bool HoldsSecret { get; init; }
}
