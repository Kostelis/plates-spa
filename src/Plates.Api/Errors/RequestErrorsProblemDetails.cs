using Microsoft.AspNetCore.Mvc;

namespace Plates.Api.Errors;

/// <summary>
/// Documentation only: the OpenAPI shape of the 400 that <see cref="RequestErrors.Problem{TError}"/> writes. A 400 with only
/// <c>detail</c> fits it too, with <c>errors</c> absent. Never constructed; the JSON on the wire comes from
/// <see cref="RequestErrors"/>.
/// </summary>
public sealed class RequestErrorsProblemDetails : ProblemDetails
{
    public IReadOnlyList<ErrorItem> Errors { get; init; } = [];
}

/// <summary>
/// Documentation only: one item of <see cref="RequestErrorsProblemDetails.Errors"/>, the union of <see cref="RequestError"/>
/// and the engine's <c>ValidationError</c> (spec step 7, "OpenAPI cleanup").
/// </summary>
public sealed class ErrorItem
{
    public int? ExerciseIndex { get; init; }

    public Guid? ExerciseId { get; init; }

    public int? SetNumber { get; init; }

    public required string Message { get; init; }
}
