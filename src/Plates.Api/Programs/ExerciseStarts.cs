using Microsoft.EntityFrameworkCore;
using Plates.Api.Data;
using Plates.Engine;

namespace Plates.Api.Programs;

/// <summary>
/// The one rule for starting a client's exercise (account decision 4): Target = starting weight, fresh scheme state, the
/// Record kept. Used by assignment and by program editing.
/// </summary>
internal static class ExerciseStarts
{
    /// <summary>
    /// Starts every given exercise again for every given client, as assignment does: Target = starting weight, fresh
    /// scheme state; an existing Record stays. A missing state row is added. Only changes the tracked entities; the
    /// caller saves them. Assignment uses it for every exercise of the program, editing for the added ones.
    /// </summary>
    internal static async Task StartAsync(
        PlatesDbContext db, ProgressionEngine engine, Guid tenantId,
        IReadOnlyCollection<Guid> clientIds, IReadOnlyCollection<TrainingProgramExercise> exercises)
    {
        if (clientIds.Count == 0 || exercises.Count == 0)
        {
            return;
        }

        var exerciseIds = exercises.Select(e => e.ExerciseId).ToList();
        var states = await db.ExerciseStates
            .Where(s => clientIds.Contains(s.ClientId) && exerciseIds.Contains(s.ExerciseId))
            .ToDictionaryAsync(s => (s.ClientId, s.ExerciseId));

        foreach (var exercise in exercises)
        {
            var start = engine.Start(AssignmentEndpoints.ToEngine(exercise));
            foreach (var clientId in clientIds)
            {
                if (!states.TryGetValue((clientId, exercise.ExerciseId), out var state))
                {
                    state = new ClientExerciseState
                    {
                        TenantId = tenantId,
                        ClientId = clientId,
                        ExerciseId = exercise.ExerciseId,
                        SchemeState = "",
                    };
                    db.ExerciseStates.Add(state);
                }

                state.Target = start.Target.Kg;
                state.SchemeState = start.SchemeState.GetRawText();
            }
        }
    }
}
