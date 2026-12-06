import { TestRequest } from '@angular/common/http/testing';
import { AppHarness, button, click, failNetwork, respond, sentBody, visibleText } from '../../testing/app-harness';
import {
  BENCH_PRESS_ID,
  CONCURRENT_WORKOUT,
  detailProblem,
  errorsProblem,
  EXTRA_SETS,
  FUTURE_DATE,
  NO_ACTIVE_PROGRAM,
  NOT_IN_PROGRAM,
  OVER_LIMIT_SET_2,
  SQUAT_ID,
  squatOutcome,
} from '../../testing/workout-fixtures';
import {
  blockText,
  clickInExercise,
  exerciseButton,
  exerciseErrors,
  formErrors,
  logReps,
  logSection7Workout,
  openWorkoutPage,
  repsField,
  respondCreated,
  rowCount,
  rowErrors,
  skipBox,
  toggleSkip,
  typeReps,
  typeWeight,
  weightField,
} from '../../testing/workout-page';

const SAVE = 'Išsaugoti treniruotę';
const REMOVE = 'Pašalinti seriją';
const ADD = 'Pridėti seriją';
const UNREACHABLE = 'Nepavyko susisiekti su serveriu. Bandykite dar kartą.';
const ENTER_REPS = 'Įveskite pakartojimų skaičių';
const ENTER_WEIGHT = 'Įveskite svorį skaičiumi';
const LOG_ONE = 'Pažymėkite bent vieną pratimą';

interface SentWorkout {
  workoutId: string;
  exercises: { exerciseId: string; sets: { weight: unknown; reps: unknown }[] }[];
}

/** Clicks save and returns the one POST /api/workouts it sent. */
async function save(app: AppHarness): Promise<TestRequest> {
  await click(app, SAVE);
  return app.http.expectOne('/api/workouts');
}

const sent = (request: TestRequest): SentWorkout => sentBody(request) as SentWorkout;

/** The section 7 workout with squat set 2 at 1000 kg, as in the presentation. */
async function log1000KgWorkout(app: AppHarness): Promise<void> {
  await logSection7Workout(app);
  await typeWeight(app, 'Pritūpimas', 2, '1000');
}

describe('Workout page: errors, fewer sets and skipped exercises', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    sessionStorage.clear();
  });

  describe('a rejected workout', () => {
    it('shows a 400 error for squat set 2 under that row, keeps every typed value and shows no result', async () => {
      const app = await openWorkoutPage();
      await log1000KgWorkout(app);

      await respond(app, await save(app), errorsProblem([{ exerciseId: SQUAT_ID, setNumber: 2, message: OVER_LIMIT_SET_2 }]), 400);

      expect(rowErrors(app, 'Pritūpimas', 2)).toBe(OVER_LIMIT_SET_2);
      expect(rowErrors(app, 'Pritūpimas', 1)).toBe('');
      expect(rowErrors(app, 'Pritūpimas', 3)).toBe('');
      expect(exerciseErrors(app, 'Pritūpimas')).toBe('');
      expect(formErrors(app)).toBe('');
      expect(weightField(app, 'Pritūpimas', 1).value).toBe('60');
      expect(weightField(app, 'Pritūpimas', 2).value).toBe('1000');
      expect(weightField(app, 'Pritūpimas', 3).value).toBe('60');
      expect([1, 2, 3].map((s) => repsField(app, 'Pritūpimas', s).value)).toEqual(['8', '8', '8']);
      expect([1, 2, 3].map((s) => weightField(app, 'Spaudimas gulint', s).value)).toEqual(['47,5', '47,5', '47,5']);
      expect([1, 2, 3].map((s) => repsField(app, 'Spaudimas gulint', s).value)).toEqual(['7', '5', '4']);
      expect(visibleText(app)).not.toContain('Treniruotė išsaugota');
      expect(visibleText(app)).not.toContain('Kitas tikslas');
      expect(button(app, SAVE).disabled).toBe(false);
    });

    it('shows an error with an exercise ID and no set number under that exercise', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);

      await respond(app, await save(app), errorsProblem([{ exerciseId: BENCH_PRESS_ID, setNumber: null, message: EXTRA_SETS }]), 400);

      expect(exerciseErrors(app, 'Spaudimas gulint')).toBe(EXTRA_SETS);
      expect([1, 2, 3].map((s) => rowErrors(app, 'Spaudimas gulint', s))).toEqual(['', '', '']);
      expect(exerciseErrors(app, 'Pritūpimas')).toBe('');
      expect(formErrors(app)).toBe('');
    });

    it('shows an error with neither an exercise nor a set above the form', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);

      await respond(app, await save(app), errorsProblem([{ exerciseId: null, setNumber: null, message: FUTURE_DATE }]), 400);

      expect(formErrors(app)).toBe(FUTURE_DATE);
      expect(exerciseErrors(app, 'Pritūpimas')).toBe('');
      expect(exerciseErrors(app, 'Spaudimas gulint')).toBe('');
    });

    it('shows several errors all at once, each in its place', async () => {
      const app = await openWorkoutPage();
      await log1000KgWorkout(app);

      await respond(
        app,
        await save(app),
        errorsProblem([
          { exerciseId: null, setNumber: null, message: FUTURE_DATE },
          { exerciseId: SQUAT_ID, setNumber: 2, message: OVER_LIMIT_SET_2 },
          { exerciseId: BENCH_PRESS_ID, setNumber: null, message: EXTRA_SETS },
        ]),
        400,
      );

      expect(formErrors(app)).toBe(FUTURE_DATE);
      expect(rowErrors(app, 'Pritūpimas', 2)).toBe(OVER_LIMIT_SET_2);
      expect(exerciseErrors(app, 'Spaudimas gulint')).toBe(EXTRA_SETS);
    });

    it('shows a request error with an exercise index under the exercise at that position of the sent request', async () => {
      // The workout endpoint sends no exercise index today; the made-up 400 checks the mapping the spec asks for.
      const app = await openWorkoutPage();
      await toggleSkip(app, 'Pritūpimas');
      await logReps(app, 'Spaudimas gulint', [7, 5, 4]);

      await respond(app, await save(app), errorsProblem([{ exerciseIndex: 0, exerciseId: null, message: 'Klaida pratime 0' }]), 400);

      expect(exerciseErrors(app, 'Spaudimas gulint')).toBe('Klaida pratime 0');
      expect(exerciseErrors(app, 'Pritūpimas')).toBe('');
      expect(formErrors(app)).toBe('');
    });

    it('shows an error for an exercise that is not on the form above the form', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);

      await respond(
        app,
        await save(app),
        errorsProblem([{ exerciseId: 'b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a99', setNumber: null, message: NOT_IN_PROGRAM }]),
        400,
      );

      expect(formErrors(app)).toBe(NOT_IN_PROGRAM);
    });

    it('shows an error for a set number with no row under its exercise', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);

      await respond(app, await save(app), errorsProblem([{ exerciseId: SQUAT_ID, setNumber: 4, message: 'Klaida 4 serijoje' }]), 400);

      expect(exerciseErrors(app, 'Pritūpimas')).toBe('Klaida 4 serijoje');
      expect(formErrors(app)).toBe('');
    });

    it('shows a 400 with only a detail above the form', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);

      await respond(app, await save(app), detailProblem(400, NO_ACTIVE_PROGRAM), 400);

      expect(formErrors(app)).toBe(NO_ACTIVE_PROGRAM);
      expect(repsField(app, 'Pritūpimas', 1).value).toBe('8');
    });

    it('shows a 409 detail above the form, and the next submit reuses the same workout ID', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);
      const first = await save(app);

      await respond(app, first, detailProblem(409, CONCURRENT_WORKOUT), 409);

      expect(formErrors(app)).toBe(CONCURRENT_WORKOUT);
      expect(repsField(app, 'Spaudimas gulint', 3).value).toBe('4');
      expect(sent(await save(app)).workoutId).toBe(sent(first).workoutId);
    });

    it.each([
      ['a network error', 0],
      ['a 500', 500],
    ])('shows „Nepavyko susisiekti su serveriu…“ after %s, keeps the form, and a retry reuses the workout ID', async (_, status) => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);
      const first = await save(app);

      if (status === 0) {
        await failNetwork(app, first);
      } else {
        await respond(app, first, { status, title: 'Internal Server Error' }, status);
      }

      expect(formErrors(app)).toBe(UNREACHABLE);
      expect(repsField(app, 'Pritūpimas', 2).value).toBe('8');
      expect(sent(await save(app)).workoutId).toBe(sent(first).workoutId);
    });

    it('clears the old errors when the workout is submitted again', async () => {
      const app = await openWorkoutPage();
      await log1000KgWorkout(app);
      await respond(
        app,
        await save(app),
        errorsProblem([
          { exerciseId: null, setNumber: null, message: FUTURE_DATE },
          { exerciseId: SQUAT_ID, setNumber: 2, message: OVER_LIMIT_SET_2 },
          { exerciseId: BENCH_PRESS_ID, setNumber: null, message: EXTRA_SETS },
        ]),
        400,
      );
      await typeWeight(app, 'Pritūpimas', 2, '60');

      await save(app);

      expect(formErrors(app)).toBe('');
      expect(rowErrors(app, 'Pritūpimas', 2)).toBe('');
      expect(exerciseErrors(app, 'Spaudimas gulint')).toBe('');
    });
  });

  describe('client checks', () => {
    it('shows „Įveskite pakartojimų skaičių“ at a row with empty reps and sends nothing', async () => {
      const app = await openWorkoutPage();
      await logReps(app, 'Pritūpimas', [8, 8]);
      await logReps(app, 'Spaudimas gulint', [7, 5, 4]);

      await click(app, SAVE);

      expect(rowErrors(app, 'Pritūpimas', 3)).toBe(ENTER_REPS);
      expect(rowErrors(app, 'Pritūpimas', 2)).toBe('');
      app.http.expectNone('/api/workouts');
    });

    it.each(['8,5', 'abc'])('shows „Įveskite pakartojimų skaičių“ for reps typed as „%s“ and sends nothing', async (typed) => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);
      await logReps(app, 'Spaudimas gulint', [7, 5]);
      await typeReps(app, 'Spaudimas gulint', 3, typed);

      await click(app, SAVE);

      expect(rowErrors(app, 'Spaudimas gulint', 3)).toBe(ENTER_REPS);
      app.http.expectNone('/api/workouts');
    });

    it.each(['', 'abc', '60 kg', '47,5,0'])('shows „Įveskite svorį skaičiumi“ for a weight typed as „%s“ and sends nothing', async (typed) => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);
      await typeWeight(app, 'Pritūpimas', 1, typed);

      await click(app, SAVE);

      expect(rowErrors(app, 'Pritūpimas', 1)).toBe(ENTER_WEIGHT);
      app.http.expectNone('/api/workouts');
    });

    it('shows both texts at a row whose weight and reps are both missing', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);
      await typeWeight(app, 'Pritūpimas', 1, '');
      await typeReps(app, 'Pritūpimas', 1, '');

      await click(app, SAVE);

      expect(rowErrors(app, 'Pritūpimas', 1)).toContain(ENTER_WEIGHT);
      expect(rowErrors(app, 'Pritūpimas', 1)).toContain(ENTER_REPS);
      app.http.expectNone('/api/workouts');
    });

    it('sends the values the server checks unchanged: 1000 kg, -5 kg, 60,3 kg, 60, 0 and -3 reps', async () => {
      const app = await openWorkoutPage();
      await typeWeight(app, 'Pritūpimas', 1, '1000');
      await typeWeight(app, 'Pritūpimas', 2, '-5');
      await typeWeight(app, 'Pritūpimas', 3, '60,3');
      await logReps(app, 'Pritūpimas', [60, 0, -3]);
      await logReps(app, 'Spaudimas gulint', [7, 5, 4]);

      const request = await save(app);

      expect(sent(request).exercises[0].sets).toEqual([
        { weight: 1000, reps: 60 },
        { weight: -5, reps: 0 },
        { weight: 60.3, reps: -3 },
      ]);
      expect(formErrors(app)).toBe('');
    });

    it('sends the workout once the checked row is fixed, and the client error is gone', async () => {
      const app = await openWorkoutPage();
      await logReps(app, 'Pritūpimas', [8, 8]);
      await logReps(app, 'Spaudimas gulint', [7, 5, 4]);
      await click(app, SAVE);
      app.http.expectNone('/api/workouts');

      await logReps(app, 'Pritūpimas', [8, 8, 8]);
      await save(app);

      expect(rowErrors(app, 'Pritūpimas', 3)).toBe('');
    });
  });

  describe('fewer sets', () => {
    it('„Pašalinti seriją“ removes the last row, and the workout is sent with fewer sets', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);

      await clickInExercise(app, 'Spaudimas gulint', REMOVE);

      expect(rowCount(app, 'Spaudimas gulint')).toBe(2);
      expect(rowCount(app, 'Pritūpimas')).toBe(3);
      const body = sent(await save(app));
      expect(body.exercises[1]).toEqual({
        exerciseId: BENCH_PRESS_ID,
        sets: [
          { weight: 47.5, reps: 7 },
          { weight: 47.5, reps: 5 },
        ],
      });
      expect(body.exercises[0].sets).toHaveLength(3);
    });

    it('removes rows down to one and adds them back up to the planned count, never beyond', async () => {
      const app = await openWorkoutPage();
      expect(exerciseButton(app, 'Pritūpimas', ADD).disabled).toBe(true);

      await clickInExercise(app, 'Pritūpimas', REMOVE);
      await clickInExercise(app, 'Pritūpimas', REMOVE);
      expect(rowCount(app, 'Pritūpimas')).toBe(1);
      expect(exerciseButton(app, 'Pritūpimas', REMOVE).disabled).toBe(true);

      await clickInExercise(app, 'Pritūpimas', ADD);
      await clickInExercise(app, 'Pritūpimas', ADD);
      expect(rowCount(app, 'Pritūpimas')).toBe(3);
      expect(exerciseButton(app, 'Pritūpimas', ADD).disabled).toBe(true);
      expect(exerciseButton(app, 'Pritūpimas', REMOVE).disabled).toBe(false);
    });

    it('adds a row back with the weight prefilled with the Target and empty reps', async () => {
      const app = await openWorkoutPage();
      await logReps(app, 'Spaudimas gulint', [7, 5, 4]);
      await typeWeight(app, 'Spaudimas gulint', 3, '45');

      await clickInExercise(app, 'Spaudimas gulint', REMOVE);
      await clickInExercise(app, 'Spaudimas gulint', ADD);

      expect(weightField(app, 'Spaudimas gulint', 3).value).toBe('47,5');
      expect(repsField(app, 'Spaudimas gulint', 3).value).toBe('');
      expect(repsField(app, 'Spaudimas gulint', 2).value).toBe('5');
    });

    it('drops a removed row’s errors, so adding the row back does not show them', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);
      await respond(app, await save(app), errorsProblem([{ exerciseId: SQUAT_ID, setNumber: 3, message: 'Klaida 3 serijoje' }]), 400);
      expect(rowErrors(app, 'Pritūpimas', 3)).toBe('Klaida 3 serijoje');

      await clickInExercise(app, 'Pritūpimas', REMOVE);
      expect(visibleText(app)).not.toContain('Klaida 3 serijoje');
      await clickInExercise(app, 'Pritūpimas', ADD);

      expect(rowErrors(app, 'Pritūpimas', 3)).toBe('');
      expect(visibleText(app)).not.toContain('Klaida 3 serijoje');
    });

    it('locks the rows and their buttons while the workout is being saved', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);

      await save(app);

      expect(exerciseButton(app, 'Pritūpimas', REMOVE).disabled).toBe(true);
      expect(skipBox(app, 'Pritūpimas').disabled).toBe(true);
      expect(weightField(app, 'Pritūpimas', 1).disabled).toBe(true);
    });
  });

  describe('skipping an exercise', () => {
    it('„Praleisti pratimą“ leaves the exercise out of the request and hides its rows, not its plan, Target and Record', async () => {
      const app = await openWorkoutPage();
      await logReps(app, 'Pritūpimas', [8, 8, 8]);

      await toggleSkip(app, 'Spaudimas gulint');

      expect(rowCount(app, 'Spaudimas gulint')).toBe(0);
      expect(() => exerciseButton(app, 'Spaudimas gulint', REMOVE)).toThrow();
      const bench = blockText(app, 'Spaudimas gulint');
      expect(bench).toContain('3 × 6–10');
      expect(bench).toContain('Tikslas: 47,5 kg');
      expect(bench).toContain('Rekordas: 58,6 kg');
      // Its empty reps are not checked: the exercise is not logged.
      const body = sent(await save(app));
      expect(body.exercises.map((e) => e.exerciseId)).toEqual([SQUAT_ID]);
    });

    it('unticking „Praleisti pratimą“ brings the rows back as typed and logs the exercise again', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);
      await typeWeight(app, 'Spaudimas gulint', 1, '45');
      await clickInExercise(app, 'Spaudimas gulint', REMOVE);

      await toggleSkip(app, 'Spaudimas gulint');
      await toggleSkip(app, 'Spaudimas gulint');

      expect(rowCount(app, 'Spaudimas gulint')).toBe(2);
      expect(weightField(app, 'Spaudimas gulint', 1).value).toBe('45');
      expect(repsField(app, 'Spaudimas gulint', 2).value).toBe('5');
      const body = sent(await save(app));
      expect(body.exercises.map((e) => e.exerciseId)).toEqual([SQUAT_ID, BENCH_PRESS_ID]);
    });

    it('shows „Pažymėkite bent vieną pratimą“ above the form and sends nothing when every exercise is skipped', async () => {
      const app = await openWorkoutPage();
      await toggleSkip(app, 'Pritūpimas');
      await toggleSkip(app, 'Spaudimas gulint');

      await click(app, SAVE);

      expect(formErrors(app)).toBe(LOG_ONE);
      app.http.expectNone('/api/workouts');
    });

    it('drops the errors of an exercise when it is skipped', async () => {
      const app = await openWorkoutPage();
      await log1000KgWorkout(app);
      await respond(
        app,
        await save(app),
        errorsProblem([
          { exerciseId: SQUAT_ID, setNumber: 2, message: OVER_LIMIT_SET_2 },
          { exerciseId: SQUAT_ID, setNumber: null, message: 'Klaida pratime' },
          { exerciseId: BENCH_PRESS_ID, setNumber: null, message: EXTRA_SETS },
        ]),
        400,
      );

      await toggleSkip(app, 'Pritūpimas');
      await toggleSkip(app, 'Pritūpimas');

      expect(rowErrors(app, 'Pritūpimas', 2)).toBe('');
      expect(exerciseErrors(app, 'Pritūpimas')).toBe('');
      expect(exerciseErrors(app, 'Spaudimas gulint')).toBe(EXTRA_SETS);
    });

    it('lists only the logged exercises in the result of a save with a skipped exercise', async () => {
      const app = await openWorkoutPage();
      await logReps(app, 'Pritūpimas', [8, 8, 8]);
      await toggleSkip(app, 'Spaudimas gulint');
      const request = await save(app);

      await respondCreated(app, request, { workoutId: sent(request).workoutId, date: '2026-12-06', exercises: [squatOutcome] });

      expect(visibleText(app)).toContain('Treniruotė išsaugota');
      expect(blockText(app, 'Pritūpimas')).toContain('Kitas tikslas: 65 kg');
      expect(visibleText(app)).not.toContain('Spaudimas gulint');
    });
  });
});
