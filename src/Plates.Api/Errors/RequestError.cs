using Microsoft.AspNetCore.Http.HttpResults;

namespace Plates.Api.Errors;

/// <summary>
/// One error of a request that carries a list of exercises, with a Lithuanian message. <see cref="ExerciseIndex"/> is the
/// 0-based position in the request's list (it tells two entries for the same exercise apart); both are null for an error
/// of the whole request.
/// </summary>
public sealed record RequestError(int? ExerciseIndex, Guid? ExerciseId, string Message)
{
    public static RequestError OfRequest(string message) => new(null, null, message);
}

public static class RequestErrors
{
    /// <summary>One 400 <c>application/problem+json</c> listing every error under <c>errors</c>, in the given order.</summary>
    public static ProblemHttpResult Problem(IReadOnlyList<RequestError> errors) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            extensions: new Dictionary<string, object?> { ["errors"] = errors });
}
