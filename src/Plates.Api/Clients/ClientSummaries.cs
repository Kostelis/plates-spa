using Plates.Api.Data;
using Plates.Engine;

namespace Plates.Api.Clients;

/// <summary>
/// The coach's client list with each client's Stuck count (glossary; spec decision 7), the one place Stuck is computed.
/// </summary>
public static class ClientSummaries
{
    /// <summary>
    /// The caller's (the coach's) clients by display name, as one SQL query. Stuck counts the exercises of the client's
    /// active program whose latest saved outcome is Failure, Deload or Limit. Latest means the last submitted workout
    /// (<see cref="Workout.SubmittedAt"/>), the order the engine progressed the state in, not the workout's Date
    /// (author's decision, 2026-12-06). An exercise with no workout yet does not count, nor does one only in a replaced
    /// program; a client with no active program has 0. Gym filters apply to every subquery.
    /// </summary>
    public static IQueryable<ClientSummaryResponse> Query(PlatesDbContext db, Guid coachId) =>
        db.Users
            .Where(u => u.CoachId == coachId)
            .OrderBy(u => u.DisplayName)
            .ThenBy(u => u.Id)
            .Select(u => new ClientSummaryResponse(
                u.Id,
                u.DisplayName,
                u.ActiveProgramId,
                db.Programs.Where(p => p.Id == u.ActiveProgramId).Select(p => p.Name).FirstOrDefault(),
                db.ProgramExercises
                    .Where(pe => pe.ProgramId == u.ActiveProgramId)
                    .Count(pe => db.WorkoutExercises
                        .Join(db.Workouts, we => we.WorkoutId, w => w.Id, (we, w) => new { we.ExerciseId, we.Code, w.ClientId, w.SubmittedAt })
                        .Where(outcome => outcome.ClientId == u.Id && outcome.ExerciseId == pe.ExerciseId)
                        .OrderByDescending(outcome => outcome.SubmittedAt)
                        .Take(1)
                        .Any(latest => latest.Code == DecisionCode.Failure
                                       || latest.Code == DecisionCode.Deload
                                       || latest.Code == DecisionCode.Limit))));
}

/// <summary>One of the coach's clients; both program fields are null when no program is assigned.</summary>
public sealed record ClientSummaryResponse(Guid ClientId, string DisplayName, Guid? ActiveProgramId, string? ActiveProgramName, int Stuck);
