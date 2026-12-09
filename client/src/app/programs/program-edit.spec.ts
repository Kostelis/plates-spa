import { TestRequest } from '@angular/common/http/testing';
import { UNREACHABLE } from '../api/api-errors';
import { ProgramResponse } from '../api/plates-api';
import { AppHarness, click, respond, sentBody, settle, signInAs, type, visibleText } from '../../testing/app-harness';
import { clickLink } from '../../testing/coach-pages';
import { serverErrorProblem } from '../../testing/coach-fixtures';
import { clientMe, coachOwnerMe } from '../../testing/fixtures';
import { fillRow, formErrors, programName, rowControl, rowErrors, rows, rowValues } from '../../testing/program-form-page';
import {
  benchPressParameters,
  catalogue,
  coachPrograms,
  DEADLIFT_ID,
  EXERCISES_URL,
  INCREMENT_NOT_PLATE_STEP,
  NAME_REQUIRED,
  PROGRAM_EDITED,
  PROGRAM_NOT_FOUND,
  PROGRAMS_URL,
  programUrl,
  squatParameters,
  strengthA,
} from '../../testing/program-fixtures';
import { BENCH_PRESS_ID, SQUAT_ID } from '../../testing/workout-fixtures';

const NEXT_WORKOUT_NOTE =
  'Pakeitimai galioja nuo kitos treniruotės; klientų tikslai ir rekordai išlieka. Naujas pratimas prasidės nuo pradinio svorio.';

/** „Jėga A“ as the API returns it, its rows as the form shows them: weights with a comma, Deload percentage as a percent. */
const squatShown = {
  exercise: SQUAT_ID,
  sets: '3',
  minReps: '5',
  maxReps: '8',
  startingWeight: '60',
  increment: '5',
  deload: '10',
  failureLimit: '2',
};
const benchPressShown = {
  exercise: BENCH_PRESS_ID,
  sets: '3',
  minReps: '6',
  maxReps: '10',
  startingWeight: '47,5',
  increment: '2,5',
  deload: '10',
  failureLimit: '2',
};

/** Signs in as the demo coach, opens /programs/{id} and answers GET /api/programs and GET /api/exercises. */
async function openProgram(
  programId = strengthA.id,
  { programs = coachPrograms as unknown, programsStatus = 200, exercises = catalogue as unknown, exercisesStatus = 200 } = {},
): Promise<AppHarness> {
  const app = await signInAs(coachOwnerMe);
  app.http.expectOne('/api/clients');
  await app.router.navigateByUrl(`/programs/${programId}`);
  await settle(app);
  const programsRequest = app.http.expectOne(PROGRAMS_URL);
  const exercisesRequest = app.http.expectOne(EXERCISES_URL);
  expect(programsRequest.request.method).toBe('GET');
  expect(exercisesRequest.request.method).toBe('GET');
  await respond(app, programsRequest, programs, programsStatus);
  await respond(app, exercisesRequest, exercises, exercisesStatus);
  return app;
}

/** „Jėga A“ with the given parameters for its squat; the bench press as in the demo. */
function strengthAWithSquat(parameters: Record<string, number>): ProgramResponse {
  return { ...strengthA, exercises: [{ ...strengthA.exercises[0], parameters }, strengthA.exercises[1]] };
}

async function save(app: AppHarness): Promise<TestRequest> {
  await click(app, 'Išsaugoti');
  const request = app.http.expectOne(programUrl(strengthA.id));
  expect(request.request.method).toBe('PUT');
  return request;
}

describe('Program editing', () => {
  it('opens from „Redaguoti“ in the program list', async () => {
    const app = await signInAs(coachOwnerMe);
    app.http.expectOne('/api/clients');
    await app.router.navigateByUrl('/programs');
    await settle(app);
    await respond(app, app.http.expectOne(PROGRAMS_URL), [strengthA]);

    await clickLink(app, 'Redaguoti');

    expect(app.router.url).toBe(`/programs/${strengthA.id}`);
    app.http.expectOne(PROGRAMS_URL);
    app.http.expectOne(EXERCISES_URL);
  });

  it('fills the form from the program: its name and a row per exercise, weights with a comma, Deload percentage as a percent', async () => {
    const app = await openProgram();

    expect(app.root.querySelector('main h1')?.textContent?.trim()).toBe('Programos redagavimas');
    expect(programName(app)).toBe('Jėga A');
    expect(rows(app)).toHaveLength(2);
    expect(rowValues(app, 0)).toEqual(squatShown);
    expect(rowValues(app, 1)).toEqual(benchPressShown);
  });

  it.each([
    { stored: 0.075, shown: '7,5' },
    { stored: 0.023, shown: '2,3' },
    { stored: 0.15, shown: '15' },
    { stored: 1, shown: '100' },
  ])('shows the stored Deload percentage $stored as „$shown“', async ({ stored, shown }) => {
    const app = await openProgram(strengthA.id, {
      programs: [strengthAWithSquat({ ...squatParameters, deloadPercentage: stored })],
    });

    expect(rowControl(app, 0, 'Mažinimo dydis, %').value).toBe(shown);
  });

  it('shows the note that changes apply from the next workout and keep Targets and Records', async () => {
    const app = await openProgram();

    expect(visibleText(app)).toContain(NEXT_WORKOUT_NOTE);
  });

  it('shows „Programa nerasta“ and no form for a program not in the list', async () => {
    const app = await openProgram('c1d2e3f4-a5b6-4c7d-8e9f-0a1b2c3d4eff');

    expect(visibleText(app)).toContain(PROGRAM_NOT_FOUND);
    expect(app.root.querySelector('form')).toBeNull();
  });

  it.each([
    { failing: 'programs', options: { programs: serverErrorProblem, programsStatus: 500 } },
    { failing: 'exercises', options: { exercises: serverErrorProblem, exercisesStatus: 500 } },
  ])('shows the unreachable message and no form when the $failing cannot be loaded', async ({ options }) => {
    const app = await openProgram(strengthA.id, options);

    expect(visibleText(app)).toContain(UNREACHABLE);
    expect(app.root.querySelector('form')).toBeNull();
  });

  it('sends the program unchanged with PUT /api/programs/{id} when nothing is edited', async () => {
    const app = await openProgram();

    const request = await save(app);

    expect(sentBody(request)).toEqual({
      name: 'Jėga A',
      exercises: [
        { exerciseId: SQUAT_ID, schemeKey: 'double-progression', parameters: squatParameters },
        { exerciseId: BENCH_PRESS_ID, schemeKey: 'double-progression', parameters: benchPressParameters },
      ],
    });
  });

  it('sends the edited name and rows with PUT /api/programs/{id}', async () => {
    const app = await openProgram();
    await type(app, 'Pavadinimas', 'Jėga A+');
    await fillRow(app, 1, { increment: '5', deload: '7,5' });
    await click(app, 'Pridėti pratimą');
    await fillRow(app, 2, { exercise: DEADLIFT_ID, sets: '1', minReps: '3', maxReps: '5', startingWeight: '100', increment: '5' });

    const request = await save(app);

    expect(sentBody(request)).toEqual({
      name: 'Jėga A+',
      exercises: [
        { exerciseId: SQUAT_ID, schemeKey: 'double-progression', parameters: squatParameters },
        {
          exerciseId: BENCH_PRESS_ID,
          schemeKey: 'double-progression',
          parameters: { ...benchPressParameters, increment: 5, deloadPercentage: 0.075 },
        },
        {
          exerciseId: DEADLIFT_ID,
          schemeKey: 'double-progression',
          parameters: { sets: 1, minReps: 3, maxReps: 5, startingWeight: 100, increment: 5, deloadPercentage: 0.1, failureLimit: 2 },
        },
      ],
    });
  });

  it('returns to /programs after the program is saved', async () => {
    const app = await openProgram();

    await respond(app, await save(app), strengthA);

    expect(app.router.url).toBe('/programs');
    app.http.expectOne(PROGRAMS_URL);
  });

  it("shows a 400's error with an exerciseIndex under that row, and one without above the form", async () => {
    const app = await openProgram();
    await fillRow(app, 1, { increment: '3' });

    await respond(
      app,
      await save(app),
      {
        title: 'Bad Request',
        status: 400,
        errors: [{ exerciseIndex: 1, exerciseId: BENCH_PRESS_ID, message: INCREMENT_NOT_PLATE_STEP }, { message: NAME_REQUIRED }],
      },
      400,
    );

    expect(app.router.url).toBe(`/programs/${strengthA.id}`);
    expect(rowErrors(app, 1)).toEqual([INCREMENT_NOT_PLATE_STEP]);
    expect(rowErrors(app, 0)).toEqual([]);
    expect(formErrors(app)).toEqual([NAME_REQUIRED]);
    expect(rowControl(app, 1, 'Prieaugis, kg').value).toBe('3');
  });

  it.each([
    { status: 404, detail: PROGRAM_NOT_FOUND },
    { status: 409, detail: PROGRAM_EDITED },
  ])("shows a $status's detail above the form and keeps the form as edited", async ({ status, detail }) => {
    const app = await openProgram();
    await type(app, 'Pavadinimas', 'Jėga A+');

    await respond(app, await save(app), { title: 'Error', status, detail }, status);

    expect(app.router.url).toBe(`/programs/${strengthA.id}`);
    expect(formErrors(app)).toEqual([detail]);
    expect(programName(app)).toBe('Jėga A+');
    expect(rows(app)).toHaveLength(2);
  });

  it('sends a client opening /programs/{id} to /workout', async () => {
    const app = await signInAs(clientMe);

    await app.router.navigateByUrl(`/programs/${strengthA.id}`);
    await settle(app);

    expect(app.router.url).toBe('/workout');
    app.http.expectNone(PROGRAMS_URL);
    app.http.expectNone(EXERCISES_URL);
  });
});
