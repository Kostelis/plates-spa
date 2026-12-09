import { UNREACHABLE } from '../api/api-errors';
import { AppHarness, respond, settle, signInAs, visibleText } from '../../testing/app-harness';
import { clickLink, link } from '../../testing/coach-pages';
import { serverErrorProblem } from '../../testing/coach-fixtures';
import { clientMe, coachOwnerMe } from '../../testing/fixtures';
import { coachPrograms, EXERCISES_URL, PROGRAMS_URL } from '../../testing/program-fixtures';

const squash = (text: string | null | undefined): string => (text ?? '').replace(/\s+/g, ' ').trim();

/** Signs in as the demo coach (who lands on /clients, left unanswered), opens /programs and answers GET /api/programs. */
async function openPrograms(programs: unknown = coachPrograms, status = 200): Promise<AppHarness> {
  const app = await signInAs(coachOwnerMe);
  app.http.expectOne('/api/clients');
  await app.router.navigateByUrl('/programs');
  await settle(app);
  const request = app.http.expectOne(PROGRAMS_URL);
  expect(request.request.method).toBe('GET');
  await respond(app, request, programs, status);
  return app;
}

/** The table's rows as the user reads them: name, exercise count, created date, the edit link. */
function programRows(app: AppHarness): string[][] {
  return Array.from(app.root.querySelectorAll('tbody tr')).map((row) =>
    Array.from(row.querySelectorAll('th, td')).map((cell) => squash(cell.textContent)),
  );
}

describe('Programs page', () => {
  it("lists the coach's programs in the API's order (newest first): name, exercise count, created date and an edit link", async () => {
    const app = await openPrograms();

    const headers = Array.from(app.root.querySelectorAll('thead th')).map((th) => squash(th.textContent));
    expect(headers).toEqual(['Pavadinimas', 'Pratimai', 'Sukurta', '']);
    expect(programRows(app)).toEqual([
      ['Trauka', '1', '2026-12-07', 'Redaguoti'],
      ['Jėga A', '2', '2026-12-05', 'Redaguoti'],
    ]);
  });

  it("links each program's edit page", async () => {
    const app = await openPrograms();

    const editLinks = Array.from(app.root.querySelectorAll<HTMLAnchorElement>('tbody a'));
    expect(editLinks.map((a) => new URL(a.href).pathname)).toEqual([
      '/programs/c1d2e3f4-a5b6-4c7d-8e9f-0a1b2c3d4e02',
      '/programs/c1d2e3f4-a5b6-4c7d-8e9f-0a1b2c3d4e01',
    ]);
  });

  it('says „Programų dar nėra“ when the coach has no programs', async () => {
    const app = await openPrograms([]);

    expect(visibleText(app)).toContain('Programų dar nėra');
    expect(app.root.querySelector('table')).toBeNull();
    expect(link(app, 'Nauja programa')).toBeTruthy();
  });

  it('opens /programs/new from „Nauja programa“', async () => {
    const app = await openPrograms();

    await clickLink(app, 'Nauja programa');

    expect(app.router.url).toBe('/programs/new');
    expect(app.http.expectOne(EXERCISES_URL).request.method).toBe('GET');
  });

  it('shows the unreachable message when the list cannot be loaded', async () => {
    const app = await openPrograms(serverErrorProblem, 500);

    expect(visibleText(app)).toContain(UNREACHABLE);
    expect(app.root.querySelector('table')).toBeNull();
  });

  it('sends a client opening /programs to /workout', async () => {
    const app = await signInAs(clientMe);

    await app.router.navigateByUrl('/programs');
    await settle(app);

    expect(app.router.url).toBe('/workout');
    app.http.expectNone(PROGRAMS_URL);
  });
});
