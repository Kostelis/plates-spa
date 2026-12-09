// The coach's API answers, mirroring the section 7 demo data (src/Plates.Api/Demo): the demo coach's client list and the
// demo client's decisions after the presenter's workout (the later one) and the seeded earlier one.
import { ClientSummaryResponse, DecisionCode, WorkoutResponse } from '../app/api/plates-api';
import { BENCH_PRESS_ID, benchPressOutcome, REASONS, SQUAT_ID, squatOutcome } from './workout-fixtures';

export const MANTAS_ID = '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a02';
export const IEVA_ID = '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a07';

export const mantas: ClientSummaryResponse = {
  clientId: MANTAS_ID,
  displayName: 'Mantas Klientas',
  activeProgramId: 'c1d2e3f4-a5b6-4c7d-8e9f-0a1b2c3d4e01',
  activeProgramName: 'Jėga A',
  stuck: 1,
};

/** A client without a program; the API sends absent values as `null`. */
export const ieva = {
  clientId: IEVA_ID,
  displayName: 'Ieva Klientė',
  activeProgramId: null,
  activeProgramName: null,
  stuck: 0,
} as unknown as ClientSummaryResponse;

/** GET /clients for the demo coach, ordered by name as the API orders it. */
export const section7Clients: ClientSummaryResponse[] = [ieva, mantas];

/** The presenter's workout (squat 60 × 8, 8, 8; bench press 47,5 × 7, 5, 4): the newest. */
export const laterWorkout: WorkoutResponse = {
  workoutId: 'd1e2f3a4-b5c6-4d7e-8f9a-0b1c2d3e4f02',
  date: '2026-12-06',
  exercises: [squatOutcome, benchPressOutcome],
};

/** The seeded earlier workout, one day before. */
export const earlierWorkout: WorkoutResponse = {
  workoutId: 'd1e2f3a4-b5c6-4d7e-8f9a-0b1c2d3e4f01',
  date: '2026-12-05',
  exercises: [
    {
      exerciseId: SQUAT_ID,
      exerciseName: 'Pritūpimas',
      target: 60,
      code: DecisionCode.Hold,
      reason: REASONS[DecisionCode.Hold],
      failureCount: 0,
      record: 74,
    },
    {
      exerciseId: BENCH_PRESS_ID,
      exerciseName: 'Spaudimas gulint',
      target: 47.5,
      code: DecisionCode.Failure,
      reason: REASONS[DecisionCode.Failure],
      failureCount: 1,
      record: 58.6,
    },
  ],
};

/** GET /clients/{id}/decisions for the demo client, newest first as the API orders it. */
export const section7Decisions: WorkoutResponse[] = [laterWorkout, earlierWorkout];

/** A workout where the squat reached the 500 kg limit; the bench press beside it holds and has no Record yet. */
export const limitWorkout = {
  workoutId: 'd1e2f3a4-b5c6-4d7e-8f9a-0b1c2d3e4f03',
  date: '2026-12-06',
  exercises: [
    {
      exerciseId: SQUAT_ID,
      exerciseName: 'Pritūpimas',
      target: 500,
      code: DecisionCode.Limit,
      reason: REASONS[DecisionCode.Limit],
      failureCount: 0,
      record: 566.7,
    },
    {
      exerciseId: BENCH_PRESS_ID,
      exerciseName: 'Spaudimas gulint',
      target: 100,
      code: DecisionCode.Hold,
      reason: REASONS[DecisionCode.Hold],
      failureCount: 0,
      record: null,
    },
  ],
} as unknown as WorkoutResponse;

/** The API's 404 for a client who is not the caller's (src/Plates.Api/Programs/AssignmentEndpoints.cs). */
export const CLIENT_NOT_FOUND = 'Klientas nerastas';

export const notFoundProblem = { title: 'Not Found', status: 404, detail: CLIENT_NOT_FOUND };

/** The API's 409 when a concurrent assignment or workout wrote the client's states first (AssignmentEndpoints.cs). */
export const ASSIGNMENT_CHANGED = 'Kliento programa ką tik pakeista. Bandykite dar kartą.';

export const assignmentUrl = (clientId: string): string => `/api/clients/${clientId}/program`;

export const serverErrorProblem = { title: 'Internal Server Error', status: 500 };
