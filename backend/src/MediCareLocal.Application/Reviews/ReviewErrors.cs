using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Reviews;

internal static class ReviewErrors
{
    public static readonly Error NotFound = new(ErrorCode.NotFound, "Not found.");

    public static readonly Error BadCursor = new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { ["cursor"] = "Use the nextCursor of the page before." },
    };
}
