import { TestRequest } from '@angular/common/http/testing';
import { UNREACHABLE } from '../api/api-errors';
import { AppHarness, click, respond, respondCreated, sentBody, settle, signInAs, type, visibleText } from '../../testing/app-harness';
import { clickLink } from '../../testing/coach-pages';
import { serverErrorProblem } from '../../testing/coach-fixtures';
import { clientMe, coachOwnerMe } from '../../testing/fixtures';
import {
  catalogue,
  coachPrograms,
  DEADLIFT_ID,
  EXERCISES_REQUIRED,
  EXERCISES_URL,
  INCREMENT_NOT_PLATE_STEP,
  NAME_REQUIRED,
  PROGRAMS_URL,
  strengthA,
} from '../../testing/program-fixtures';
import { BENCH_PRESS_ID, SQUAT_ID } from '../../testing/workout-fixtures';

const squash = (text: string | null | undefined): string => (text ?? '').replace(/\s+/g, ' ').trim();

/** What the coach types in one exercise row; the select takes the Catalogue exercise's ID. */
interface RowInput {
  exercise?: string;
  sets?: string;
  minReps?: string;
  maxReps?: string;
  startingWeight?: string;
  increment?: string;
  deload?: string;
  failureLimit?: string;
}

const labels: Record<keyof RowInput, string> = {
  exercise: 'Pratimas',
  sets: 'Serijos',
  minReps: 'Min. pakartojimų',
  maxReps: 'Maks. pakartojimų',
  startingWeight: 'Pradinis svoris, kg',
  increment: 'Prieaugis, kg',
  deload: 'Mažinimo dydis, %',
  failureLimit: 'Nesėkmių riba',
};

/** „Jėga A“ as the coach types it: the squat's weights with a dot, the bench press's with a comma. */
const squatRow: RowInput = { exercise: SQUAT_ID, sets: '3', minReps: '5', maxReps: '8', startingWeight: '60', increment: '5' };
const benchPressRow: RowInput = { exercise: BENCH_PRESS_ID, sets: '3', minReps: '6', maxReps: '10', startingWeight: '47,5', increment: '2.5' };

/** The parameters sent for those rows, with the prefilled Deload percentage (10 % → 0.1) and Failure limit. */
const squatSent = { sets: 3, minReps: 5, maxReps: 8, startingWeight: 60, increment: 5, deloadPercentage: 0.1, failureLimit: 2 };
const benchPressSent = { sets: 3, minReps: 6, maxReps: 10, startingWeight: 47.5, increment: 2.5, deloadPercentage: 0.1, failureLimit: 2 };

/** Signs in as the demo coach, opens /programs/new and answers GET /api/exercises. */
async function openNewProgram(exercises: unknown = catalogue, status = 200): Promise<AppHarness> {
  const app = await signInAs(coachOwnerMe);
  app.http.expectOne('/api/clients');
  await app.router.navigateByUrl('/programs/new');
  await settle(app);
  const request = app.http.expectOne(EXERCISES_URL);
  expect(request.request.method).toBe('GET');
  await respond(app, request, exercises, status);
  return app;
}

/** The exercise rows, in the order shown. */
function rows(app: AppHarness): HTMLFieldSetElement[] {
  return Array.from(app.root.querySelectorAll<HTMLFieldSetElement>('fieldset.program-exercise'));
}

function row(app: AppHarness, index: number): HTMLFieldSetElement {
  const found = rows(app)[index];
  if (!found) {
    throw new Error(`No exercise row ${index}.`);
  }
  return found;
}

/** The control labelled `label` in row `index`. */
function rowControl(app: AppHarness, index: number, label: string): HTMLInputElement | HTMLSelectElement {
  const fieldset = row(app, index);
  const found = Array.from(fieldset.querySelectorAll('label')).find((l) => squash(l.textContent) === label);
  const control = found?.htmlFor ? fieldset.querySelector<HTMLInputElement | HTMLSelectElement>(`#${found.htmlFor}`) : null;
  if (!control) {
    throw new Error(`No field "${label}" in row ${index}.`);
  }
  return control;
}

async function fillRow(app: AppHarness, index: number, input: RowInput): Promise<void> {
  for (const [key, value] of Object.entries(input) as [keyof RowInput, string][]) {
    const control = rowControl(app, index, labels[key]);
    control.value = value;
    control.dispatchEvent(new Event(control instanceof HTMLSelectElement ? 'change' : 'input'));
    await settle(app);
  }
}

async function clickInRow(app: AppHarness, index: number, name: string): Promise<void> {
  const found = Array.from(row(app, index).querySelectorAll('button')).find((b) => squash(b.textContent) === name);
  if (!found) {
    throw new Error(`No button "${name}" in row ${index}.`);
  }
  found.click();
  await settle(app);
}

function rowButton(app: AppHarness, index: number, name: string): HTMLButtonElement {
  const found = Array.from(row(app, index).querySelectorAll('button')).find((b) => squash(b.textContent) === name);
  if (!found) {
    throw new Error(`No button "${name}" in row ${index}.`);
  }
  return found;
}

/** The errors shown inside row `index`. */
function rowErrors(app: AppHarness, index: number): string[] {
  return Array.from(row(app, index).querySelectorAll('.field-error, .row-errors li')).map((e) => squash(e.textContent));
}

/** The errors shown above the form. */
function formErrors(app: AppHarness): string[] {
  return Array.from(app.root.querySelectorAll('.form-errors li')).map((e) => squash(e.textContent));
}

/** Types „Jėga A“: the name, the squat in the first row, the bench press in a second. */
async function typeStrengthA(app: AppHarness): Promise<void> {
  await type(app, 'Pavadinimas', 'Jėga A');
  await fillRow(app, 0, squatRow);
  await click(app, 'Pridėti pratimą');
  await fillRow(app, 1, benchPressRow);
}

async function save(app: AppHarness): Promise<TestRequest> {
  await click(app, 'Išsaugoti');
  const request = app.http.expectOne(PROGRAMS_URL);
  expect(request.request.method).toBe('POST');
  return request;
}

/** The exercise IDs in the sent body, in order. */
function sentExerciseIds(request: TestRequest): string[] {
  return (sentBody(request) as { exercises: { exerciseId: string }[] }).exercises.map((e) => e.exerciseId);
}

describe('New program form', () => {
  it('offers the Catalogue exercises from GET /api/exercises in the exercise select', async () => {
    const app = await openNewProgram();

    expect(app.root.querySelector('main h1')?.textContent?.trim()).toBe('Nauja programa');
    const options = Array.from((rowControl(app, 0, 'Pratimas') as HTMLSelectElement).options);
    expect(options.map((o) => squash(o.textContent))).toEqual(['—', 'Mirties trauka', 'Pritūpimas', 'Spaudimas gulint']);
    expect(options.map((o) => o.value)).toEqual(['', DEADLIFT_ID, SQUAT_ID, BENCH_PRESS_ID]);
  });

  it('starts with one empty row, Deload percentage 10 and Failure limit 2 prefilled', async () => {
    const app = await openNewProgram();

    expect(rows(app)).toHaveLength(1);
    expect(rowControl(app, 0, 'Pratimas').value).toBe('');
    for (const label of ['Serijos', 'Min. pakartojimų', 'Maks. pakartojimų', 'Pradinis svoris, kg', 'Prieaugis, kg']) {
      expect(rowControl(app, 0, label).value).toBe('');
    }
    expect(rowControl(app, 0, 'Mažinimo dydis, %').value).toBe('10');
    expect(rowControl(app, 0, 'Nesėkmių riba').value).toBe('2');
  });

  it('prefills Deload percentage 10 and Failure limit 2 in an added row', async () => {
    const app = await openNewProgram();

    await click(app, 'Pridėti pratimą');

    expect(rows(app)).toHaveLength(2);
    expect(rowControl(app, 1, 'Pratimas').value).toBe('');
    expect(rowControl(app, 1, 'Serijos').value).toBe('');
    expect(rowControl(app, 1, 'Mažinimo dydis, %').value).toBe('10');
    expect(rowControl(app, 1, 'Nesėkmių riba').value).toBe('2');
  });

  it('sends POST /api/programs with the double progression scheme and the typed parameters, weights with a comma or a dot', async () => {
    const app = await openNewProgram();
    await typeStrengthA(app);

    const request = await save(app);

    expect(sentBody(request)).toEqual({
      name: 'Jėga A',
      exercises: [
        { exerciseId: SQUAT_ID, schemeKey: 'double-progression', parameters: squatSent },
        { exerciseId: BENCH_PRESS_ID, schemeKey: 'double-progression', parameters: benchPressSent },
      ],
    });
  });

  it.each([
    { typed: '10', sent: 0.1 },
    { typed: '7,5', sent: 0.075 },
    { typed: '7.5', sent: 0.075 },
    { typed: '2,3', sent: 0.023 },
  ])('sends the Deload percentage „$typed“ as the fraction $sent', async ({ typed, sent }) => {
    const app = await openNewProgram();
    await type(app, 'Pavadinimas', 'Jėga A');
    await fillRow(app, 0, { ...squatRow, deload: typed, failureLimit: '3' });

    const request = await save(app);

    const body = sentBody(request) as { exercises: { parameters: { deloadPercentage: number; failureLimit: number } }[] };
    expect(body.exercises[0].parameters.deloadPercentage).toBe(sent);
    expect(body.exercises[0].parameters.failureLimit).toBe(3);
  });

  it('returns to /programs after the program is created', async () => {
    const app = await openNewProgram();
    await typeStrengthA(app);

    await respondCreated(app, await save(app), strengthA);

    expect(app.router.url).toBe('/programs');
    await respond(app, app.http.expectOne(PROGRAMS_URL), coachPrograms);
    expect(visibleText(app)).toContain('Jėga A');
  });

  it('moves a row up and down, and the request follows the order shown', async () => {
    const app = await openNewProgram();
    await typeStrengthA(app);
    await click(app, 'Pridėti pratimą');
    await fillRow(app, 2, { ...squatRow, exercise: DEADLIFT_ID });

    await clickInRow(app, 2, 'Aukštyn'); // squat, deadlift, bench press
    await clickInRow(app, 0, 'Žemyn'); // deadlift, squat, bench press

    expect(rowControl(app, 0, 'Pratimas').value).toBe(DEADLIFT_ID);
    expect(sentExerciseIds(await save(app))).toEqual([DEADLIFT_ID, SQUAT_ID, BENCH_PRESS_ID]);
  });

  it('cannot move the first row up or the last row down', async () => {
    const app = await openNewProgram();
    await click(app, 'Pridėti pratimą');

    expect(rowButton(app, 0, 'Aukštyn').disabled).toBe(true);
    expect(rowButton(app, 0, 'Žemyn').disabled).toBe(false);
    expect(rowButton(app, 1, 'Aukštyn').disabled).toBe(false);
    expect(rowButton(app, 1, 'Žemyn').disabled).toBe(true);
  });

  it('removes a row from the form and from the request, keeping the other rows as typed', async () => {
    const app = await openNewProgram();
    await typeStrengthA(app);

    await clickInRow(app, 0, 'Pašalinti');

    expect(rows(app)).toHaveLength(1);
    expect(rowControl(app, 0, 'Pradinis svoris, kg').value).toBe('47,5');
    const body = sentBody(await save(app)) as { exercises: unknown[] };
    expect(body.exercises).toEqual([{ exerciseId: BENCH_PRESS_ID, schemeKey: 'double-progression', parameters: benchPressSent }]);
  });

  it('leaves an empty exercise list to the server and shows its message above the form', async () => {
    const app = await openNewProgram();
    await type(app, 'Pavadinimas', 'Jėga A');
    await clickInRow(app, 0, 'Pašalinti');

    const request = await save(app);
    expect(sentBody(request)).toEqual({ name: 'Jėga A', exercises: [] });
    await respond(app, request, { title: 'Bad Request', status: 400, errors: [{ message: EXERCISES_REQUIRED }] }, 400);

    expect(formErrors(app)).toEqual([EXERCISES_REQUIRED]);
  });

  it('catches empty and non-numeric fields before sending, each under its field', async () => {
    const app = await openNewProgram();
    await fillRow(app, 0, { sets: '3,5', minReps: '', maxReps: 'aštuoni', startingWeight: '60 kg', increment: '', deload: 'daug', failureLimit: '' });

    await click(app, 'Išsaugoti');

    app.http.expectNone(PROGRAMS_URL);
    expect(visibleText(app)).toContain(NAME_REQUIRED);
    expect(rowErrors(app, 0)).toEqual([
      'Pasirinkite pratimą',
      'Įveskite sveikąjį skaičių',
      'Įveskite sveikąjį skaičių',
      'Įveskite sveikąjį skaičių',
      'Įveskite svorį skaičiumi',
      'Įveskite svorį skaičiumi',
      'Įveskite procentus skaičiumi',
      'Įveskite sveikąjį skaičių',
    ]);
  });

  it('leaves every other rule to the server: a zero, a negative number or a weight off the plate step is sent', async () => {
    const app = await openNewProgram();
    await type(app, 'Pavadinimas', 'Jėga A');
    await fillRow(app, 0, { ...squatRow, sets: '0', minReps: '-1', increment: '3', deload: '150' });

    const request = await save(app);

    const body = sentBody(request) as { exercises: { parameters: Record<string, number> }[] };
    expect(body.exercises[0].parameters).toEqual({ ...squatSent, sets: 0, minReps: -1, increment: 3, deloadPercentage: 1.5 });
  });

  it("shows a 400's error with an exerciseIndex under that row and keeps the typed values", async () => {
    const app = await openNewProgram();
    await typeStrengthA(app);
    await fillRow(app, 1, { increment: '3' });

    await respond(
      app,
      await save(app),
      { title: 'Bad Request', status: 400, errors: [{ exerciseIndex: 1, exerciseId: BENCH_PRESS_ID, message: INCREMENT_NOT_PLATE_STEP }] },
      400,
    );

    expect(app.router.url).toBe('/programs/new');
    expect(rowErrors(app, 1)).toEqual([INCREMENT_NOT_PLATE_STEP]);
    expect(rowErrors(app, 0)).toEqual([]);
    expect(formErrors(app)).toEqual([]);
    expect((app.root.querySelector('#program-name') as HTMLInputElement).value).toBe('Jėga A');
    expect(rowControl(app, 1, 'Prieaugis, kg').value).toBe('3');
    expect(rowControl(app, 1, 'Pradinis svoris, kg').value).toBe('47,5');
  });

  it("keeps a row's server error with the row when the row is moved", async () => {
    const app = await openNewProgram();
    await typeStrengthA(app);
    await respond(
      app,
      await save(app),
      { title: 'Bad Request', status: 400, errors: [{ exerciseIndex: 1, exerciseId: BENCH_PRESS_ID, message: INCREMENT_NOT_PLATE_STEP }] },
      400,
    );

    await clickInRow(app, 1, 'Aukštyn');

    expect(rowErrors(app, 0)).toEqual([INCREMENT_NOT_PLATE_STEP]);
    expect(rowErrors(app, 1)).toEqual([]);
  });

  it("shows a 400's error without an exerciseIndex above the form", async () => {
    const app = await openNewProgram();
    await typeStrengthA(app);
    await type(app, 'Pavadinimas', '   ');
    // Whitespace is not empty to the client; the API trims the name.
    const request = await save(app);

    await respond(app, request, { title: 'Bad Request', status: 400, errors: [{ message: NAME_REQUIRED }] }, 400);

    expect(formErrors(app)).toEqual([NAME_REQUIRED]);
    expect(rowErrors(app, 0)).toEqual([]);
    expect(rowErrors(app, 1)).toEqual([]);
  });

  it('shows the unreachable message above the form when the save fails, and saves again', async () => {
    const app = await openNewProgram();
    await typeStrengthA(app);

    await respond(app, await save(app), serverErrorProblem, 500);
    expect(formErrors(app)).toEqual([UNREACHABLE]);

    await respondCreated(app, await save(app), strengthA);
    expect(app.router.url).toBe('/programs');
  });

  it('disables „Išsaugoti“ while the program is being saved', async () => {
    const app = await openNewProgram();
    await typeStrengthA(app);

    await save(app);

    expect(Array.from(app.root.querySelectorAll('button')).find((b) => squash(b.textContent) === 'Išsaugoti')?.disabled).toBe(true);
  });

  it('shows the unreachable message and no form when the Catalogue cannot be loaded', async () => {
    const app = await openNewProgram(serverErrorProblem, 500);

    expect(visibleText(app)).toContain(UNREACHABLE);
    expect(rows(app)).toHaveLength(0);
    expect(app.root.querySelector('#program-name')).toBeNull();
  });

  it('goes back to /programs from „Atšaukti“ without sending anything', async () => {
    const app = await openNewProgram();
    await type(app, 'Pavadinimas', 'Jėga A');

    await clickLink(app, 'Atšaukti');

    expect(app.router.url).toBe('/programs');
    app.http.expectOne(PROGRAMS_URL);
    app.http.expectNone((request) => request.method === 'POST');
  });

  it('sends a client opening /programs/new to /workout', async () => {
    const app = await signInAs(clientMe);

    await app.router.navigateByUrl('/programs/new');
    await settle(app);

    expect(app.router.url).toBe('/workout');
    app.http.expectNone(EXERCISES_URL);
  });
});
