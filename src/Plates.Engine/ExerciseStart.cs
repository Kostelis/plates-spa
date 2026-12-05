using System.Text.Json;

namespace Plates.Engine;

/// <summary>Where a client starts an exercise when a program is assigned: the first Target and the scheme's fresh state.</summary>
public sealed record ExerciseStart(Weight Target, JsonElement SchemeState);
