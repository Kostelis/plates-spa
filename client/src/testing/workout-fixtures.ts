// The workout page's API answers, mirroring the section 7 demo data (src/Plates.Api/Demo): today's Targets after the
// seeded earlier workout, and the result of the presenter's workout (squat 60 × 8, 8, 8; bench press 47,5 × 7, 5, 4).
import { DecisionCode, TargetResponse, WorkoutOutcomeResponse, WorkoutResponse } from '../app/api/plates-api';

export const SQUAT_ID = 'b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a01';
export const BENCH_PRESS_ID = 'b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a02';

/** The engine's reason texts (src/Plates.Engine/DecisionTexts.cs), as the API sends them. */
export const REASONS: Record<DecisionCode, string> = {
  [DecisionCode.Increase]: 'Visose serijose pasiektas pakartojimų maksimumas – svoris didinamas.',
  [DecisionCode.Limit]: 'Pasiekta 500 kg riba – automatinė progresija sustabdyta, sprendžia treneris.',
  [DecisionCode.Hold]: 'Ne visose serijose pasiektas maksimumas – svoris nekeičiamas.',
  [DecisionCode.Failure]: 'Ne visose serijose pasiektas minimumas – svoris nekeičiamas.',
  [DecisionCode.Deload]: 'Pasiekta nesėkmių riba – svoris mažinamas.',
};

export const squatTarget: TargetResponse = {
  exerciseId: SQUAT_ID,
  exerciseName: 'Pritūpimas',
  schemeKey: 'double-progression',
  sets: 3,
  parameters: { sets: 3, minReps: 5, maxReps: 8, startingWeight: 60, increment: 5 },
  target: 60,
  record: 74,
};

export const benchPressTarget: TargetResponse = {
  exerciseId: BENCH_PRESS_ID,
  exerciseName: 'Spaudimas gulint',
  schemeKey: 'double-progression',
  sets: 3,
  parameters: { sets: 3, minReps: 6, maxReps: 10, startingWeight: 47.5, increment: 2.5 },
  target: 47.5,
  record: 58.6,
};

/** GET /me/targets for the seeded client, in program order. */
export const section7Targets: TargetResponse[] = [squatTarget, benchPressTarget];

export const squatOutcome: WorkoutOutcomeResponse = {
  exerciseId: SQUAT_ID,
  exerciseName: 'Pritūpimas',
  target: 65,
  code: DecisionCode.Increase,
  reason: REASONS[DecisionCode.Increase],
  failureCount: 0,
  record: 76,
};

export const benchPressOutcome: WorkoutOutcomeResponse = {
  exerciseId: BENCH_PRESS_ID,
  exerciseName: 'Spaudimas gulint',
  target: 42.5,
  code: DecisionCode.Deload,
  reason: REASONS[DecisionCode.Deload],
  failureCount: 0,
  record: 58.6,
};

/** POST /workouts' answer to the section 7 workout; `workoutId` is the one sent. */
export function section7Result(workoutId: string): WorkoutResponse {
  return { workoutId, date: '2026-12-06', exercises: [squatOutcome, benchPressOutcome] };
}

// The API's rejection texts (src/Plates.Engine/WorkoutValidator.cs, src/Plates.Api/Workouts/WorkoutEndpoints.cs), as sent.
export const OVER_LIMIT_SET_2 = '2-osios serijos svoris 1000 kg viršija 500 kg ribą';
export const EXTRA_SETS = 'Pratime atlikta 4 serijos, programoje numatytos 3';
export const FUTURE_DATE = 'Treniruotės data negali būti ateityje';
export const NOT_IN_PROGRAM = 'Pratimo nėra programoje';
export const NO_ACTIVE_PROGRAM = 'Jums nepriskirta programa';
export const CONCURRENT_WORKOUT = 'Tuo pačiu metu išsaugota kita treniruotė. Pateikite treniruotę dar kartą.';

/** One item of a 400's `errors`, as the API serializes it: absent values are `null`. */
export interface ErrorItemBody {
  exerciseId?: string | null;
  setNumber?: number | null;
  exerciseIndex?: number | null;
  message: string;
}

/** A 400 listing `errors` (the engine's rule 1 errors, or request errors with an exercise index). */
export function errorsProblem(errors: ErrorItemBody[]): unknown {
  return { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.1', title: 'Bad Request', status: 400, errors };
}

/** A problem with only `detail` (a 400 request shape error or no active program, a 409). */
export function detailProblem(status: number, detail: string): unknown {
  return { title: status === 409 ? 'Conflict' : 'Bad Request', status, detail };
}
