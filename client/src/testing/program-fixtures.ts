// The coach's programs and the Catalogue, mirroring the section 7 demo data (src/Plates.Api/Demo and
// src/Plates.Api/Data/CatalogueExercises.cs): program „Jėga A“ with the squat (3 × 5–8, 60 kg, +5 kg) and the bench press
// (3 × 6–10, 47,5 kg, +2,5 kg).
import { CatalogueExerciseResponse, ProgramResponse } from '../app/api/plates-api';
import { BENCH_PRESS_ID, SQUAT_ID } from './workout-fixtures';

export const PROGRAMS_URL = '/api/programs';
export const EXERCISES_URL = '/api/exercises';

export const DEADLIFT_ID = 'b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a03';

/** GET /exercises: the Catalogue, ordered by name as the API orders it. */
export const catalogue: CatalogueExerciseResponse[] = [
  { id: DEADLIFT_ID, name: 'Mirties trauka' },
  { id: SQUAT_ID, name: 'Pritūpimas' },
  { id: BENCH_PRESS_ID, name: 'Spaudimas gulint' },
];

/** The scheme's parameters as the API stores and returns them, defaults filled in. */
export const squatParameters = { sets: 3, minReps: 5, maxReps: 8, startingWeight: 60, increment: 5, deloadPercentage: 0.1, failureLimit: 2 };
export const benchPressParameters = { sets: 3, minReps: 6, maxReps: 10, startingWeight: 47.5, increment: 2.5, deloadPercentage: 0.1, failureLimit: 2 };

export const strengthA: ProgramResponse = {
  id: 'c1d2e3f4-a5b6-4c7d-8e9f-0a1b2c3d4e01',
  name: 'Jėga A',
  createdAt: '2026-12-05T12:00:00+00:00',
  exercises: [
    { exerciseId: SQUAT_ID, exerciseName: 'Pritūpimas', schemeKey: 'double-progression', parameters: squatParameters },
    { exerciseId: BENCH_PRESS_ID, exerciseName: 'Spaudimas gulint', schemeKey: 'double-progression', parameters: benchPressParameters },
  ],
};

/** A newer program of the same coach with one exercise. */
export const deadliftDay: ProgramResponse = {
  id: 'c1d2e3f4-a5b6-4c7d-8e9f-0a1b2c3d4e02',
  name: 'Trauka',
  createdAt: '2026-12-07T12:00:00+00:00',
  exercises: [
    {
      exerciseId: DEADLIFT_ID,
      exerciseName: 'Mirties trauka',
      schemeKey: 'double-progression',
      parameters: { sets: 1, minReps: 3, maxReps: 5, startingWeight: 100, increment: 5, deloadPercentage: 0.1, failureLimit: 2 },
    },
  ],
};

/** GET /programs for the demo coach, newest first as the API orders it. */
export const coachPrograms: ProgramResponse[] = [deadliftDay, strengthA];

/** The engine's Increment message (src/Plates.Engine/DoubleProgressionScheme.cs). */
export const INCREMENT_NOT_PLATE_STEP = 'Prieaugis turi būti 2,5 kg kartotinis';

/** The API's program messages (src/Plates.Api/Programs/ProgramEndpoints.cs). */
export const NAME_REQUIRED = 'Programos pavadinimas negali būti tuščias';
export const EXERCISES_REQUIRED = 'Programoje turi būti bent vienas pratimas';
export const PROGRAM_EDITED = 'Programa ką tik pakeista. Bandykite dar kartą.';

/** The API's 404 detail for a program of no coach's list (src/Plates.Api/Programs/AssignmentEndpoints.cs). */
export const PROGRAM_NOT_FOUND = 'Programa nerasta';

export const programUrl = (programId: string): string => `${PROGRAMS_URL}/${programId}`;
