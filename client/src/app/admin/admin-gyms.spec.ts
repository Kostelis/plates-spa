import { TestRequest } from '@angular/common/http/testing';
import { AdminGymResponse, CreateGymResponse, MeResponse, Plan } from '../api/plates-api';
import {
  AppHarness,
  button,
  click,
  field,
  respond,
  sentBody,
  settle,
  signInAs,
  type,
  visibleText,
} from '../../testing/app-harness';
import { clientMe, ownerMe, platformAdminMe } from '../../testing/fixtures';

const GYMS_URL = '/api/admin/gyms';
const DEMO_GYM_ID = '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a01';
const planUrl = (id: string): string => `/api/admin/gyms/${id}/plan`;

const demoGym: AdminGymResponse = {
  id: DEMO_GYM_ID,
  name: 'Plates demonstracinis klubas',
  plan: Plan.UpTo5Clients,
  clientLimit: 5,
  clientCount: 1,
};

/** The API sends `null` for an unlimited Plan's limit. */
const unlimitedGym = {
  id: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0b01',
  name: 'Šiaurės jėga',
  plan: Plan.Unlimited,
  clientLimit: null,
  clientCount: 42,
};

const created: CreateGymResponse = {
  gym: {
    id: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0c01',
    name: 'Kauno jėga',
    plan: Plan.UpTo5Clients,
    clientLimit: 5,
    clientCount: 0,
  },
  ownerInvitation: {
    id: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0c02',
    roles: ['coach', 'owner'],
    expiresAt: '2026-12-16T12:00:00+00:00',
    link: 'http://localhost/invite/owner-token-1',
  },
};

const squash = (text: string | null | undefined): string => (text ?? '').replace(/\s+/g, ' ').trim();

/** Signs in as the platform administrator (who lands on /admin/gyms) and answers GET /api/admin/gyms. */
async function openGyms(gyms: unknown[] = [demoGym, unlimitedGym]): Promise<AppHarness> {
  const app = await signInAs(platformAdminMe);
  const list = app.http.expectOne(GYMS_URL);
  expect(list.request.method).toBe('GET');
  await respond(app, list, gyms);
  return app;
}

/** The table row of the Gym named `name`. */
function gymRow(app: AppHarness, name: string): HTMLTableRowElement {
  const row = Array.from(app.root.querySelectorAll<HTMLTableRowElement>('tbody tr')).find(
    (r) => squash(r.cells[0]?.textContent) === name,
  );
  if (!row) {
    throw new Error(`No row for "${name}".`);
  }
  return row;
}

function planSelect(app: AppHarness, name: string): HTMLSelectElement {
  const select = gymRow(app, name).querySelector('select');
  if (!select) {
    throw new Error(`No Plan select in the row of "${name}".`);
  }
  return select;
}

/** The row as the user reads it: name, the chosen Plan's label and the client count. */
function rowCells(app: AppHarness, name: string): string[] {
  const row = gymRow(app, name);
  return Array.from(row.cells).map((cell) => {
    const select = cell.querySelector('select');
    return select ? squash(select.selectedOptions[0]?.textContent) : squash(cell.textContent);
  });
}

async function choosePlan(app: AppHarness, name: string, plan: Plan): Promise<void> {
  const select = planSelect(app, name);
  select.value = plan;
  select.dispatchEvent(new Event('change'));
  await settle(app);
}

/** The text shown with a field: its label, input and error messages. */
function fieldText(app: AppHarness, label: string): string {
  return squash(field(app, label).closest('.field')?.textContent);
}

/** POST /admin/gyms answers 201 Created; app-harness's `respond` answers successes with 200. */
async function respondCreated(app: AppHarness, request: TestRequest, body: unknown): Promise<void> {
  request.flush(new Blob([JSON.stringify(body)], { type: 'application/json' }), { status: 201, statusText: 'Created' });
  await settle(app);
}

function stubClipboard(writeText: (text: string) => Promise<void>): ReturnType<typeof vi.fn> {
  const spy = vi.fn(writeText);
  Object.defineProperty(navigator, 'clipboard', { value: { writeText: spy }, configurable: true });
  return spy;
}

describe('Administrator: Gyms', () => {
  afterEach(() => {
    sessionStorage.clear();
    Reflect.deleteProperty(navigator, 'clipboard');
  });

  it('lists every Gym with its Plan and client count', async () => {
    const app = await openGyms();

    expect(app.router.url).toBe('/admin/gyms');
    expect(rowCells(app, 'Plates demonstracinis klubas')).toEqual(['Plates demonstracinis klubas', 'Iki 5 klientų', '1 iš 5']);
    expect(rowCells(app, 'Šiaurės jėga')).toEqual(['Šiaurės jėga', 'Neribotas', '42, neribota']);
  });

  it('says so when there are no Gyms yet', async () => {
    const app = await openGyms([]);

    expect(visibleText(app)).toContain('Sporto salių dar nėra');
  });

  it("changes a Gym's Plan and updates the row from the response", async () => {
    const app = await openGyms();

    await choosePlan(app, 'Plates demonstracinis klubas', Plan.UpTo30Clients);

    const change = app.http.expectOne(planUrl(DEMO_GYM_ID));
    expect(change.request.method).toBe('PUT');
    expect(sentBody(change)).toEqual({ plan: 'UpTo30Clients' });
    await respond(app, change, { ...demoGym, plan: Plan.UpTo30Clients, clientLimit: 30 });

    expect(rowCells(app, 'Plates demonstracinis klubas')).toEqual(['Plates demonstracinis klubas', 'Iki 30 klientų', '1 iš 30']);
  });

  it.each([
    { status: 404, body: { status: 404, detail: 'Sporto salė nerasta' }, message: 'Sporto salė nerasta' },
    { status: 400, body: { status: 400, errors: { plan: ['Pasirinkite planą'] } }, message: 'Pasirinkite planą' },
  ])("shows the server's message and restores the Plan when the change answers $status", async ({ status, body, message }) => {
    const app = await openGyms();

    await choosePlan(app, 'Plates demonstracinis klubas', Plan.Unlimited);
    await respond(app, app.http.expectOne(planUrl(DEMO_GYM_ID)), body, status);

    expect(visibleText(app)).toContain(message);
    expect(planSelect(app, 'Plates demonstracinis klubas').value).toBe('UpTo5Clients');
    expect(rowCells(app, 'Plates demonstracinis klubas')).toEqual(['Plates demonstracinis klubas', 'Iki 5 klientų', '1 iš 5']);
  });

  it('creates a Gym, adds its row and shows the owner\'s link', async () => {
    const app = await openGyms();
    await type(app, 'Pavadinimas', '  Kauno jėga ');
    field(app, 'Savininkas taip pat treneris').click();
    await settle(app);
    await click(app, 'Sukurti');

    const create = app.http.expectOne(GYMS_URL);
    expect(create.request.method).toBe('POST');
    expect(sentBody(create)).toEqual({ name: 'Kauno jėga', alsoCoach: true });
    expect(button(app, 'Sukurti').disabled).toBe(true);
    await respondCreated(app, create, created);

    expect(rowCells(app, 'Kauno jėga')).toEqual(['Kauno jėga', 'Iki 5 klientų', '0 iš 5']);
    expect(visibleText(app)).toContain('Savininko kvietimo nuoroda');
    expect(visibleText(app)).toContain('http://localhost/invite/owner-token-1');
    expect(field(app, 'Pavadinimas').value).toBe('');
  });

  it('sends alsoCoach false when the box is not ticked', async () => {
    const app = await openGyms();
    await type(app, 'Pavadinimas', 'Kauno jėga');
    await click(app, 'Sukurti');

    expect(sentBody(app.http.expectOne(GYMS_URL))).toEqual({ name: 'Kauno jėga', alsoCoach: false });
  });

  it("copies the owner's link with „Kopijuoti“", async () => {
    const writeText = stubClipboard(() => Promise.resolve());
    const app = await openGyms();
    await type(app, 'Pavadinimas', 'Kauno jėga');
    await click(app, 'Sukurti');
    await respondCreated(app, app.http.expectOne(GYMS_URL), created);

    await click(app, 'Kopijuoti');

    expect(writeText).toHaveBeenCalledWith('http://localhost/invite/owner-token-1');
    expect(visibleText(app)).toContain('Nukopijuota');
  });

  it('asks to copy the link by hand when the clipboard refuses', async () => {
    stubClipboard(() => Promise.reject(new Error('denied')));
    const app = await openGyms();
    await type(app, 'Pavadinimas', 'Kauno jėga');
    await click(app, 'Sukurti');
    await respondCreated(app, app.http.expectOne(GYMS_URL), created);

    await click(app, 'Kopijuoti');

    expect(visibleText(app)).toContain('Nepavyko nukopijuoti. Pažymėkite nuorodą ir nukopijuokite ją.');
  });

  it('asks for the name and sends nothing when it is empty', async () => {
    const app = await openGyms();
    await type(app, 'Pavadinimas', '   ');

    await click(app, 'Sukurti');

    expect(fieldText(app, 'Pavadinimas')).toContain('Įveskite sporto salės pavadinimą');
    app.http.verify();
  });

  it("shows the server's field error under the name", async () => {
    const app = await openGyms();
    await type(app, 'Pavadinimas', 'Kauno jėga');
    await click(app, 'Sukurti');

    await respond(
      app,
      app.http.expectOne(GYMS_URL),
      { status: 400, errors: { name: ['Sporto salės pavadinimas negali būti ilgesnis nei 200 simbolių'] } },
      400,
    );

    expect(fieldText(app, 'Pavadinimas')).toContain('Sporto salės pavadinimas negali būti ilgesnis nei 200 simbolių');
    expect(button(app, 'Sukurti').disabled).toBe(false);
  });

  it.each<{ who: string; me: MeResponse; startPage: string }>([
    { who: 'a client', me: clientMe, startPage: '/workout' },
    { who: 'an owner', me: ownerMe, startPage: '/gym' },
  ])('sends $who opening /admin/gyms to their start page', async ({ me, startPage }) => {
    const app = await signInAs(me);

    await app.router.navigateByUrl('/admin/gyms');
    await settle(app);

    expect(app.router.url).toBe(startPage);
    expect(app.http.match(GYMS_URL)).toEqual([]);
  });
});
