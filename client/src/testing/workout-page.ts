// Helpers for the workout page tests, on top of the one seam (app-harness.ts).
import { TestRequest } from '@angular/common/http/testing';
import { TargetResponse } from '../app/api/plates-api';
import { AppHarness, field, respond, settle, signInAs, type } from './app-harness';
import { clientMe } from './fixtures';
import { section7Targets } from './workout-fixtures';

/** Signs in as the demo client (who lands on /workout) and answers GET /api/me/targets with `targets`. */
export async function openWorkoutPage(targets: TargetResponse[] = section7Targets): Promise<AppHarness> {
  const app = await signInAs(clientMe);
  await respond(app, app.http.expectOne('/api/me/targets'), targets);
  return app;
}

export function weightField(app: AppHarness, exercise: string, set: number): HTMLInputElement {
  return field(app, `${exercise}, ${set} serija: svoris`);
}

export function repsField(app: AppHarness, exercise: string, set: number): HTMLInputElement {
  return field(app, `${exercise}, ${set} serija: pakartojimai`);
}

/** Types the reps of each set in order; the weights stay as prefilled. */
export async function logReps(app: AppHarness, exercise: string, reps: number[]): Promise<void> {
  for (const [i, value] of reps.entries()) {
    await type(app, `${exercise}, ${i + 1} serija: pakartojimai`, String(value));
  }
}

/** Types a set's weight as text, e.g. „47,5“. */
export async function typeWeight(app: AppHarness, exercise: string, set: number, text: string): Promise<void> {
  await type(app, `${exercise}, ${set} serija: svoris`, text);
}

/** Logs the section 7 workout: squat 60 × 8, 8, 8 and bench press 47,5 × 7, 5, 4 (weights as prefilled). */
export async function logSection7Workout(app: AppHarness): Promise<void> {
  await logReps(app, 'Pritūpimas', [8, 8, 8]);
  await logReps(app, 'Spaudimas gulint', [7, 5, 4]);
}

export const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

/** The text of the exercise block (`<article>`) headed by `exercise`, on the form or in the result. */
export function blockText(app: AppHarness, exercise: string): string {
  const block = Array.from(app.root.querySelectorAll('article')).find(
    (a) => a.querySelector('h2, h3')?.textContent?.trim() === exercise,
  );
  if (!block) {
    throw new Error(`No block for "${exercise}".`);
  }
  return (block.textContent ?? '').replace(/\s+/g, ' ').trim();
}

/** Answers POST /workouts with 201 Created; app-harness's `respond` answers successes with 200 (the replay). */
export async function respondCreated(app: AppHarness, request: TestRequest, body: unknown): Promise<void> {
  request.flush(new Blob([JSON.stringify(body)], { type: 'application/json' }), { status: 201, statusText: 'Created' });
  await settle(app);
}

// Node's process.env, typed here: the project has no @types/node. Node applies a TZ change at once.
const env = (globalThis as unknown as { process: { env: Record<string, string | undefined> } }).process.env;
const originalTimeZone = env['TZ'];

/** Runs the test in `timeZone` (an IANA name), so a local time and its UTC offset are known. */
export function useTimeZone(timeZone: string): void {
  env['TZ'] = timeZone;
}

export function restoreTimeZone(): void {
  if (originalTimeZone === undefined) {
    delete env['TZ'];
  } else {
    env['TZ'] = originalTimeZone;
  }
}
