namespace MediCareLocal.Domain.Reviews;

/// <summary>The public answer of the doctor or the clinic to a review.</summary>
/// <param name="Text">Plain text, never HTML.</param>
/// <param name="By">The login that wrote it. Not public.</param>
/// <param name="At">In UTC.</param>
public sealed record ReviewReply(string Text, string By, DateTime At);
