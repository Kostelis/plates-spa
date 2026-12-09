// Helpers for the coach's pages (client list, a client's decisions), on top of the one seam (app-harness.ts).
import { ClientSummaryResponse, WorkoutResponse } from '../app/api/plates-api';
import { AppHarness, respond, settle, signInAs } from './app-harness';
import { MANTAS_ID, section7Clients, section7Decisions } from './coach-fixtures';
import { coachPrograms, PROGRAMS_URL } from './program-fixtures';
import { coachOwnerMe } from './fixtures';

export const decisionsUrl = (clientId: string): string => `/api/clients/${clientId}/decisions`;

const squash = (text: string | null | undefined): string => (text ?? '').replace(/\s+/g, ' ').trim();

/** Signs in as the demo coach (who lands on /clients) and answers GET /api/clients with `clients`. */
export async function openClientList(clients: ClientSummaryResponse[] = section7Clients): Promise<AppHarness> {
  const app = await signInAs(coachOwnerMe);
  await respond(app, app.http.expectOne('/api/clients'), clients);
  return app;
}

/** The link whose text is `text`, e.g. a client's name or „← Visi klientai“. */
export function link(app: AppHarness, text: string): HTMLAnchorElement {
  const found = Array.from(app.root.querySelectorAll('a')).find((a) => squash(a.textContent) === text);
  if (!found) {
    throw new Error(`No link "${text}".`);
  }
  return found;
}

/** Clicks a link as the user does (the router handles it). */
export async function clickLink(app: AppHarness, text: string): Promise<void> {
  link(app, text).click();
  await settle(app);
}

/**
 * Opens the demo client's decisions from the list and answers both requests the page sends:
 * GET /api/clients/{id}/decisions with `decisions` and GET /api/clients with `clients`.
 */
export async function openDecisions(
  decisions: WorkoutResponse[] = section7Decisions,
  clients: ClientSummaryResponse[] = section7Clients,
): Promise<AppHarness> {
  const app = await openClientList(clients);
  await clickLink(app, 'Mantas Klientas');
  await respond(app, app.http.expectOne('/api/clients'), clients);
  await respond(app, app.http.expectOne(decisionsUrl(MANTAS_ID)), decisions);
  return app;
}

/** The client list's table row of `name`. */
export function clientRow(app: AppHarness, name: string): HTMLTableRowElement {
  const row = Array.from(app.root.querySelectorAll('tbody tr')).find(
    (r) => squash(r.querySelector('td, th')?.textContent) === name,
  );
  if (!row) {
    throw new Error(`No row for "${name}".`);
  }
  return row as HTMLTableRowElement;
}

export function clientRowText(app: AppHarness, name: string): string {
  return squash(clientRow(app, name).textContent);
}

/** The cell under „Įstrigę pratimai“ in the row of `name`. */
export function stuckCell(app: AppHarness, name: string): HTMLElement {
  const headers = Array.from(app.root.querySelectorAll('thead th')).map((th) => squash(th.textContent));
  const column = headers.indexOf('Įstrigę pratimai');
  const cell = clientRow(app, name).children[column];
  if (column < 0 || !cell) {
    throw new Error('No „Įstrigę pratimai“ column.');
  }
  return cell as HTMLElement;
}

/** Every workout on the decisions page, as text, in the order shown (a `<section>` per workout). */
export function workoutSections(app: AppHarness): string[] {
  return Array.from(app.root.querySelectorAll('section')).map((s) => squash(s.textContent));
}

/** The `<article>` of `exercise` in the workout shown at `workoutIndex` (0 = the top one). */
export function outcomeBlock(app: AppHarness, workoutIndex: number, exercise: string): HTMLElement {
  const section = app.root.querySelectorAll('section')[workoutIndex];
  const block = Array.from(section?.querySelectorAll('article') ?? []).find(
    (a) => squash(a.querySelector('h3')?.textContent) === exercise,
  );
  if (!block) {
    throw new Error(`No "${exercise}" in workout ${workoutIndex}.`);
  }
  return block;
}

export function outcomeText(app: AppHarness, workoutIndex: number, exercise: string): string {
  return squash(outcomeBlock(app, workoutIndex, exercise).textContent);
}

/** Whether the element is highlighted for the coach's attention (a Stuck count above zero, a Limit row). */
export function isHighlighted(element: HTMLElement): boolean {
  return element.classList.contains('attention');
}

/** The link `text` in the client list row of `name`, e.g. „Keisti programą“. */
export function rowLink(app: AppHarness, name: string, text: string): HTMLAnchorElement {
  const found = Array.from(clientRow(app, name).querySelectorAll('a')).find((a) => squash(a.textContent) === text);
  if (!found) {
    throw new Error(`No link "${text}" in the row of "${name}".`);
  }
  return found;
}

/**
 * Opens the assignment page of `clientId` from the client list's „Keisti programą“ and answers both requests the page
 * sends: GET /api/clients with `clients` and GET /api/programs with `programs` (each as a body, or a problem with its status).
 */
export async function openAssignment(
  clientId: string = MANTAS_ID,
  {
    clients = section7Clients as unknown,
    clientsStatus = 200,
    programs = coachPrograms as unknown,
    programsStatus = 200,
  }: { clients?: unknown; clientsStatus?: number; programs?: unknown; programsStatus?: number } = {},
): Promise<AppHarness> {
  const app = await openClientList();
  await app.router.navigateByUrl(`/clients/${clientId}/program`);
  await settle(app);
  await respond(app, app.http.expectOne('/api/clients'), clients, clientsStatus);
  await respond(app, app.http.expectOne(PROGRAMS_URL), programs, programsStatus);
  return app;
}

/** The radio option of the program `name` on the assignment page. */
export function programOption(app: AppHarness, name: string): HTMLInputElement {
  const label = Array.from(app.root.querySelectorAll('label')).find((l) => squash(l.textContent) === name);
  const input = label?.querySelector<HTMLInputElement>('input[type="radio"]');
  if (!input) {
    throw new Error(`No program option "${name}".`);
  }
  return input;
}

/** Chooses the program `name` as the user does (a click on its radio button). */
export async function chooseProgram(app: AppHarness, name: string): Promise<void> {
  programOption(app, name).click();
  await settle(app);
}

/** The names of the program options in the order shown. */
export function programOptions(app: AppHarness): string[] {
  return Array.from(app.root.querySelectorAll('label'))
    .filter((l) => l.querySelector('input[type="radio"]'))
    .map((l) => squash(l.textContent));
}
