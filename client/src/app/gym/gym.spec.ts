import { MeResponse } from '../api/plates-api';
import { UNREACHABLE } from '../api/api-errors';
import {
  AppHarness,
  button,
  click,
  field,
  respond,
  respondCreated,
  respondNoContent,
  sentBody,
  settle,
  signInAs,
  visibleText,
} from '../../testing/app-harness';
import { coachOwnerMe, ownerMe } from '../../testing/fixtures';
import {
  adminInvitation,
  CHOOSE_COACH,
  chooseCoachProblem,
  clientInvitation,
  clientLink,
  COACHES_URL,
  coachInvitation,
  coachLink,
  demoCoaches,
  demoUsage,
  GYM_URL,
  invitationUrl,
  INVITATIONS_URL,
  LIMIT_REACHED,
  limitProblem,
  pendingInvitations,
  ruta,
  tomas,
  unlimitedUsage,
} from '../../testing/gym-fixtures';

const squash = (text: string | null | undefined): string => (text ?? '').replace(/\s+/g, ' ').trim();

/** Signs in as `me` (an owner lands on /gym, a coach-owner opens it) and answers the page's three requests. */
async function openGym(
  me: MeResponse = ownerMe,
  { usage = demoUsage as unknown, invitations = pendingInvitations as unknown[] } = {},
): Promise<AppHarness> {
  const app = await signInAs(me);
  if (me.roles.includes('coach')) {
    // A coach lands on /clients; its request is left unanswered.
    app.http.expectOne('/api/clients');
    await app.router.navigateByUrl('/gym');
    await settle(app);
  }
  await respond(app, app.http.expectOne(GYM_URL), usage);
  await respond(app, app.http.expectOne(COACHES_URL), demoCoaches);
  await respond(app, app.http.expectOne(INVITATIONS_URL), invitations);
  return app;
}

/** After an Invitation is created or revoked, the page reloads the usage and the list. */
async function answerReload(app: AppHarness, usage: unknown = demoUsage, invitations: unknown[] = pendingInvitations): Promise<void> {
  const reloadUsage = app.http.expectOne(GYM_URL);
  expect(reloadUsage.request.method).toBe('GET');
  await respond(app, reloadUsage, usage);
  const reloadList = app.http.expectOne(INVITATIONS_URL);
  expect(reloadList.request.method).toBe('GET');
  await respond(app, reloadList, invitations);
}

function coachSelect(app: AppHarness): HTMLSelectElement {
  return field(app, 'Treneris') as unknown as HTMLSelectElement;
}

async function chooseCoach(app: AppHarness, coachId: string): Promise<void> {
  const select = coachSelect(app);
  select.value = coachId;
  select.dispatchEvent(new Event('change'));
  await settle(app);
}

/** The pending list's rows as the user reads them: role, inviter, coach, expiry, the revoke button. */
function invitationRows(app: AppHarness): string[][] {
  return Array.from(app.root.querySelectorAll<HTMLTableRowElement>('table.invitations tbody tr')).map((row) =>
    Array.from(row.cells).map((cell) => squash(cell.textContent)),
  );
}

/** Clicks „Atšaukti“ in the list's row number `index`. */
async function revoke(app: AppHarness, index: number): Promise<void> {
  const row = app.root.querySelectorAll<HTMLTableRowElement>('table.invitations tbody tr')[index];
  const revokeButton = Array.from(row.querySelectorAll('button')).find((b) => squash(b.textContent) === 'Atšaukti');
  if (!revokeButton) {
    throw new Error(`No „Atšaukti“ in row ${index}.`);
  }
  revokeButton.click();
  await settle(app);
}

function stubClipboard(): ReturnType<typeof vi.fn> {
  const spy = vi.fn(() => Promise.resolve());
  Object.defineProperty(navigator, 'clipboard', { value: { writeText: spy }, configurable: true });
  return spy;
}

describe('Owner: Gym page', () => {
  afterEach(() => {
    sessionStorage.clear();
    Reflect.deleteProperty(navigator, 'clipboard');
  });

  it('sends GET /api/gym with the token and shows the Gym, its Plan and the client count', async () => {
    const app = await signInAs(ownerMe, 'owner-token');

    expect(app.router.url).toBe('/gym');
    const usage = app.http.expectOne(GYM_URL);
    expect(usage.request.method).toBe('GET');
    expect(usage.request.headers.get('Authorization')).toBe('Bearer owner-token');
    await respond(app, usage, demoUsage);

    expect(visibleText(app)).toContain('Plates demonstracinis klubas');
    expect(visibleText(app)).toContain('Planas: Iki 5 klientų');
    expect(visibleText(app)).toContain('Klientai: 1, laukiantys kvietimai: 1, iš viso 2 iš 5');
  });

  it('shows the client count without a limit on the unlimited Plan', async () => {
    const app = await openGym(ownerMe, { usage: unlimitedUsage });

    expect(visibleText(app)).toContain('Planas: Neribotas');
    expect(visibleText(app)).toContain('Klientai: 30, laukiantys kvietimai: 2, iš viso 32');
    expect(visibleText(app)).not.toContain('iš viso 32 iš');
  });

  it('shows „Kraunama…“ until GET /api/gym is answered', async () => {
    const app = await signInAs(ownerMe);

    app.http.expectOne(GYM_URL);
    expect(visibleText(app)).toContain('Kraunama…');
    expect(app.root.querySelector('table')).toBeNull();
  });

  it('shows „Nepavyko susisiekti su serveriu…“ when the page cannot load', async () => {
    const app = await signInAs(ownerMe);

    await respond(app, app.http.expectOne(GYM_URL), { status: 500 }, 500);

    expect(visibleText(app)).toContain(UNREACHABLE);
  });

  it('invites a coach, shows the link with „Kopijuoti“ and reloads the usage and the list', async () => {
    const writeText = stubClipboard();
    const app = await openGym();

    await click(app, 'Pakviesti trenerį');

    const create = app.http.expectOne(INVITATIONS_URL);
    expect(create.request.method).toBe('POST');
    expect(sentBody(create)).toEqual({ role: 'coach' });
    await respondCreated(app, create, coachLink);
    await answerReload(app, demoUsage, [coachInvitation, ...pendingInvitations]);

    expect(visibleText(app)).toContain('Trenerio kvietimo nuoroda');
    expect(visibleText(app)).toContain('http://localhost/invite/coach-token-1');
    expect(invitationRows(app)).toHaveLength(4);

    await click(app, 'Kopijuoti');
    expect(writeText).toHaveBeenCalledWith('http://localhost/invite/coach-token-1');
    expect(visibleText(app)).toContain('Nukopijuota');
  });

  it('lists the Gym\'s coaches and preselects an owner who is also a coach', async () => {
    const app = await openGym(coachOwnerMe);

    const select = coachSelect(app);
    expect(Array.from(select.options).map((o) => squash(o.textContent)).filter((t) => t !== '—')).toEqual([
      'Rūta Trenerė',
      'Tomas Treneris',
    ]);
    expect(select.value).toBe(ruta.id);
  });

  it('invites a client for the preselected coach-owner', async () => {
    const app = await openGym(coachOwnerMe);

    await click(app, 'Pakviesti klientą');

    const create = app.http.expectOne(INVITATIONS_URL);
    expect(create.request.method).toBe('POST');
    expect(sentBody(create)).toEqual({ role: 'client', coachId: ruta.id });
  });

  it('invites a client for the chosen coach, shows the link and reloads the usage and the list', async () => {
    const app = await openGym();

    await chooseCoach(app, tomas.id);
    await click(app, 'Pakviesti klientą');

    const create = app.http.expectOne(INVITATIONS_URL);
    expect(sentBody(create)).toEqual({ role: 'client', coachId: tomas.id });
    await respondCreated(app, create, clientLink);
    await answerReload(app, { ...demoUsage, pendingClientInvitations: 2, clientCount: 3 });

    expect(visibleText(app)).toContain('Kliento kvietimo nuoroda');
    expect(visibleText(app)).toContain('http://localhost/invite/client-token-1');
    expect(visibleText(app)).toContain('Klientai: 1, laukiantys kvietimai: 2, iš viso 3 iš 5');
  });

  it("preselects no coach for an owner without the coach role and shows the server's „Pasirinkite trenerį“ under the select", async () => {
    const app = await openGym(ownerMe);
    expect(coachSelect(app).value).toBe('');

    await click(app, 'Pakviesti klientą');

    const create = app.http.expectOne(INVITATIONS_URL);
    expect(sentBody(create)).toEqual({ role: 'client' });
    await respond(app, create, chooseCoachProblem, 400);

    expect(squash(coachSelect(app).closest('.field')?.textContent)).toContain(CHOOSE_COACH);
  });

  it("shows the limit's message above the buttons when inviting a client is refused", async () => {
    const app = await openGym(coachOwnerMe);

    await click(app, 'Pakviesti klientą');
    await respond(app, app.http.expectOne(INVITATIONS_URL), limitProblem, 400);

    const message = Array.from(app.root.querySelectorAll('[role="alert"]')).find((e) => squash(e.textContent) === LIMIT_REACHED);
    expect(message).toBeDefined();
    expect(message!.compareDocumentPosition(button(app, 'Pakviesti trenerį')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(visibleText(app)).not.toContain('kvietimo nuoroda');
  });

  it('lists the pending Invitations with role, inviter or „Administratorius“, the client\'s coach and the expiry', async () => {
    const app = await openGym();

    const rows = invitationRows(app);
    expect(rows.map((row) => row.slice(0, 3))).toEqual([
      ['Klientas', 'Ona Savininkė', 'Tomas Treneris'],
      ['Treneris', 'Rūta Trenerė', ''],
      ['Savininkas', 'Administratorius', ''],
    ]);
    expect(rows.map((row) => row[3].slice(0, 10))).toEqual(['2026-12-16', '2026-12-15', '2026-12-14']);
    expect(rows.every((row) => row[4] === 'Atšaukti')).toBe(true);
    expect(visibleText(app)).toContain('Galioja iki');
  });

  it('says so when no Invitation is pending', async () => {
    const app = await openGym(ownerMe, { invitations: [] });

    expect(visibleText(app)).toContain('Laukiančių kvietimų nėra');
    expect(app.root.querySelector('table.invitations')).toBeNull();
  });

  it('revokes an Invitation with „Atšaukti“ and reloads the usage and the list', async () => {
    const app = await openGym();

    await revoke(app, 0);

    const remove = app.http.expectOne(invitationUrl(clientInvitation.id));
    expect(remove.request.method).toBe('DELETE');
    await respondNoContent(app, remove);
    await answerReload(app, { ...demoUsage, pendingClientInvitations: 0, clientCount: 1 }, [coachInvitation, adminInvitation]);

    expect(invitationRows(app).map((row) => row[0])).toEqual(['Treneris', 'Savininkas']);
    expect(visibleText(app)).toContain('Klientai: 1, laukiantys kvietimai: 0, iš viso 1 iš 5');
  });

  it.each([
    { status: 400, detail: 'Atšaukti galima tik laukiantį kvietimą' },
    { status: 404, detail: 'Kvietimas nerastas' },
  ])("shows the server's message when revoking answers $status", async ({ status, detail }) => {
    const app = await openGym();

    await revoke(app, 1);
    await respond(app, app.http.expectOne(invitationUrl(coachInvitation.id)), { status, detail }, status);

    expect(visibleText(app)).toContain(detail);
  });

  it('keeps the new link and shows the message when the reload after inviting fails', async () => {
    const app = await openGym();

    await click(app, 'Pakviesti trenerį');
    await respondCreated(app, app.http.expectOne(INVITATIONS_URL), coachLink);
    await respond(app, app.http.expectOne(GYM_URL), { status: 500 }, 500);
    await respond(app, app.http.expectOne(INVITATIONS_URL), pendingInvitations);

    expect(visibleText(app)).toContain('http://localhost/invite/coach-token-1');
    expect(visibleText(app)).toContain(UNREACHABLE);
    expect(visibleText(app)).toContain('Klientai: 1, laukiantys kvietimai: 1, iš viso 2 iš 5');
  });

  it('reloads the usage and the list when revoking answers 400, since the row is out of date', async () => {
    const app = await openGym();

    await revoke(app, 0);
    await respond(app, app.http.expectOne(invitationUrl(clientInvitation.id)), { status: 400, detail: 'Atšaukti galima tik laukiantį kvietimą' }, 400);
    await answerReload(app, { ...demoUsage, clientUsers: 2, pendingClientInvitations: 0 }, [coachInvitation, adminInvitation]);

    expect(visibleText(app)).toContain('Atšaukti galima tik laukiantį kvietimą');
    expect(invitationRows(app).map((row) => row[0])).toEqual(['Treneris', 'Savininkas']);
  });
});
