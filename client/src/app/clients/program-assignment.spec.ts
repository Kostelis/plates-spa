import { TestRequest } from '@angular/common/http/testing';
import { UNREACHABLE } from '../api/api-errors';
import {
  AppHarness,
  button,
  click,
  failNetwork,
  respond,
  respondNoContent,
  sentBody,
  settle,
  visibleText,
} from '../../testing/app-harness';
import {
  ASSIGNMENT_CHANGED,
  assignmentUrl,
  CLIENT_NOT_FOUND,
  IEVA_ID,
  MANTAS_ID,
  section7Clients,
  serverErrorProblem,
} from '../../testing/coach-fixtures';
import { chooseProgram, link, openAssignment, openClientList, programOption, programOptions } from '../../testing/coach-pages';
import { deadliftDay, PROGRAM_NOT_FOUND, PROGRAMS_URL, strengthA } from '../../testing/program-fixtures';

const RESET_WARNING =
  'Priskyrus programą, visų jos pratimų tikslai prasidės nuo pradinio svorio, nesėkmių skaitikliai – nuo 0; rekordai išlieka.';

/** Clicks „Priskirti“ and returns the PUT it sends. */
async function assign(app: AppHarness, clientId = MANTAS_ID): Promise<TestRequest> {
  await click(app, 'Priskirti');
  const request = app.http.expectOne(assignmentUrl(clientId));
  expect(request.request.method).toBe('PUT');
  return request;
}

describe('Program assignment (coach)', () => {
  afterEach(() => sessionStorage.clear());

  it('sends GET /api/clients and GET /api/programs with the token and shows „Kraunama…“ and no form until both are answered', async () => {
    const app = await openClientList();
    await app.router.navigateByUrl(`/clients/${MANTAS_ID}/program`);
    await settle(app);

    const clients = app.http.expectOne('/api/clients');
    const programs = app.http.expectOne(PROGRAMS_URL);
    expect(clients.request.headers.get('Authorization')).toBe('Bearer signed-in-token');
    expect(programs.request.method).toBe('GET');
    expect(programs.request.headers.get('Authorization')).toBe('Bearer signed-in-token');
    expect(visibleText(app)).toContain('Kraunama…');
    expect(app.root.querySelector('input[type="radio"]')).toBeNull();

    await respond(app, clients, section7Clients);

    expect(visibleText(app)).toContain('Kraunama…');
  });

  it("shows the client's name, the current program, the coach's programs in the API's order and the reset warning", async () => {
    const app = await openAssignment(MANTAS_ID);

    expect(app.root.querySelector('main h1')?.textContent?.trim()).toBe('Mantas Klientas');
    expect(visibleText(app)).toContain('Dabartinė programa: Jėga A');
    expect(programOptions(app)).toEqual(['Trauka', 'Jėga A']);
    expect(visibleText(app)).toContain(RESET_WARNING);
  });

  it('selects the current program', async () => {
    const app = await openAssignment(MANTAS_ID);

    expect(programOption(app, 'Jėga A').checked).toBe(true);
    expect(programOption(app, 'Trauka').checked).toBe(false);
  });

  it('shows „Programa nepriskirta“, no program selected and „Priskirti“ disabled for a client without a program', async () => {
    const app = await openAssignment(IEVA_ID);

    expect(app.root.querySelector('main h1')?.textContent?.trim()).toBe('Ieva Klientė');
    expect(visibleText(app)).toContain('Dabartinė programa: Programa nepriskirta');
    expect(programOption(app, 'Jėga A').checked).toBe(false);
    expect(programOption(app, 'Trauka').checked).toBe(false);
    expect(button(app, 'Priskirti').disabled).toBe(true);
  });

  it('sends PUT /api/clients/{id}/program with the chosen programId and returns to /clients', async () => {
    const app = await openAssignment(IEVA_ID);
    await chooseProgram(app, 'Trauka');

    const request = await assign(app, IEVA_ID);
    expect(sentBody(request)).toEqual({ programId: deadliftDay.id });
    await respondNoContent(app, request);

    expect(app.router.url).toBe('/clients');
    app.http.expectOne('/api/clients');
  });

  it('assigns the current program again when it stays chosen (its exercises start over)', async () => {
    const app = await openAssignment(MANTAS_ID);

    const request = await assign(app);

    expect(sentBody(request)).toEqual({ programId: strengthA.id });
  });

  it('disables „Priskirti“ while waiting for the answer', async () => {
    const app = await openAssignment(MANTAS_ID);

    await assign(app);

    expect(button(app, 'Priskirti').disabled).toBe(true);
  });

  it.each([
    ['client', CLIENT_NOT_FOUND],
    ['program', PROGRAM_NOT_FOUND],
  ])('shows the API detail of a 404 (%s), stays on the page and enables „Priskirti“ again', async (_, detail) => {
    const app = await openAssignment(MANTAS_ID);

    await respond(app, await assign(app), { title: 'Not Found', status: 404, detail }, 404);

    expect(app.root.querySelector('[role="alert"]')?.textContent?.trim()).toBe(detail);
    expect(app.router.url).toBe(`/clients/${MANTAS_ID}/program`);
    expect(button(app, 'Priskirti').disabled).toBe(false);
  });

  it('shows the API detail of a 409 „Kliento programa ką tik pakeista…“', async () => {
    const app = await openAssignment(MANTAS_ID);

    await respond(app, await assign(app), { title: 'Conflict', status: 409, detail: ASSIGNMENT_CHANGED }, 409);

    expect(app.root.querySelector('[role="alert"]')?.textContent?.trim()).toBe(ASSIGNMENT_CHANGED);
    expect(app.router.url).toBe(`/clients/${MANTAS_ID}/program`);
  });

  it('shows „Nepavyko susisiekti su serveriu…“ when the PUT gets no answer', async () => {
    const app = await openAssignment(MANTAS_ID);

    await failNetwork(app, await assign(app));

    expect(app.root.querySelector('[role="alert"]')?.textContent?.trim()).toBe(UNREACHABLE);
  });

  it('shows „Programų dar nėra“ with a link „Nauja programa“ to /programs/new and no „Priskirti“ when the coach has no programs', async () => {
    const app = await openAssignment(MANTAS_ID, { programs: [] });

    expect(visibleText(app)).toContain('Programų dar nėra');
    expect(link(app, 'Nauja programa').getAttribute('href')).toBe('/programs/new');
    expect(visibleText(app)).not.toContain('Priskirti');
  });

  it('shows „Klientas nerastas“ and no form when the client is not in the coach\'s list', async () => {
    const app = await openAssignment('0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a99');

    expect(visibleText(app)).toContain(CLIENT_NOT_FOUND);
    expect(app.root.querySelector('input[type="radio"]')).toBeNull();
  });

  it.each([
    ['GET /api/clients', { clientsStatus: 500, clients: serverErrorProblem }],
    ['GET /api/programs', { programsStatus: 500, programs: serverErrorProblem }],
  ])('shows „Nepavyko susisiekti su serveriu…“ and no form when %s fails', async (_, failure) => {
    const app = await openAssignment(MANTAS_ID, failure);

    expect(app.root.querySelector('[role="alert"]')?.textContent?.trim()).toBe(UNREACHABLE);
    expect(app.root.querySelector('input[type="radio"]')).toBeNull();
  });

  it('has „← Visi klientai“ back to /clients', async () => {
    const app = await openAssignment(MANTAS_ID);

    expect(link(app, '← Visi klientai').getAttribute('href')).toBe('/clients');
  });
});
