import {
  AppHarness,
  button,
  click,
  failNetwork,
  field,
  FUTURE,
  PASSWORD,
  respond,
  sentBody,
  settle,
  signInAs,
  startApp,
  type,
  visibleText,
} from '../../testing/app-harness';
import { clientMe, coachMe, coachOwnerMe, ownerMe } from '../../testing/fixtures';

const TOKEN = 'invitation-token-1';
const LOOKUP_URL = `/api/invitations/${TOKEN}`;
const ACCEPT_URL = `/api/invitations/${TOKEN}/accept`;

/** Midday UTC, so the local date is the same in every time zone the tests may run in. */
const clientLookup = { gymName: 'Plates demonstracinis klubas', roles: ['client'], expiresAt: '2026-12-16T12:00:00+00:00' };

/** Opens the link and answers the lookup. */
async function openInvitation(lookup: unknown = clientLookup): Promise<AppHarness> {
  const app = await startApp(`/invite/${TOKEN}`);
  await respond(app, app.http.expectOne(LOOKUP_URL), lookup);
  return app;
}

async function fillForm(app: AppHarness): Promise<void> {
  await type(app, 'Vardas', 'Mantas Klientas');
  await type(app, 'El. paštas', 'klientas@plates.example');
  await type(app, 'Slaptažodis', PASSWORD);
}

/** The text shown with a field: its label, input and error messages. */
function fieldText(app: AppHarness, label: string): string {
  return (field(app, label).closest('.field')?.textContent ?? '').replace(/\s+/g, ' ').trim();
}

function hasForm(app: AppHarness): boolean {
  return app.root.querySelector('form') !== null;
}

describe('Accepting an invitation', () => {
  afterEach(() => sessionStorage.clear());

  it('looks the invitation up without a token and names the Gym, the role and the expiry', async () => {
    const app = await startApp(`/invite/${TOKEN}`);

    const lookup = app.http.expectOne(LOOKUP_URL);
    expect(lookup.request.method).toBe('GET');
    expect(lookup.request.headers.has('Authorization')).toBe(false);
    await respond(app, lookup, clientLookup);

    expect(app.router.url).toBe(`/invite/${TOKEN}`);
    expect(visibleText(app)).toContain('Kvietimas į Plates demonstracinis klubas');
    expect(visibleText(app)).toContain('Rolė: klientas');
    expect(visibleText(app)).toContain('Galioja iki 2026-12-16');
    expect(button(app, 'Prisijungti prie sporto salės')).toBeTruthy();
  });

  it('lists every role of the invitation in Lithuanian', async () => {
    const app = await openInvitation({ ...clientLookup, roles: ['coach', 'owner'] });

    expect(visibleText(app)).toContain('Rolės: treneris, savininkas');
  });

  it.each([
    [404, 'Kvietimas nerastas'],
    [409, 'Kvietimas jau panaudotas'],
    [410, 'Kvietimo galiojimas baigėsi'],
    [410, 'Kvietimas atšauktas'],
  ])("shows the server's message and no form when the lookup answers %i (%s)", async (status, detail) => {
    const app = await startApp(`/invite/${TOKEN}`);

    await respond(app, app.http.expectOne(LOOKUP_URL), { status, detail }, status);

    expect(visibleText(app)).toContain(detail);
    expect(hasForm(app)).toBe(false);
  });

  it('says the server cannot be reached when the lookup fails', async () => {
    const app = await startApp(`/invite/${TOKEN}`);

    await failNetwork(app, app.http.expectOne(LOOKUP_URL));

    expect(visibleText(app)).toContain('Nepavyko susisiekti su serveriu. Bandykite dar kartą.');
    expect(hasForm(app)).toBe(false);
  });

  it('asks for every empty field and sends nothing', async () => {
    const app = await openInvitation();

    await click(app, 'Prisijungti prie sporto salės');

    expect(fieldText(app, 'Vardas')).toContain('Įveskite vardą');
    expect(fieldText(app, 'El. paštas')).toContain('Įveskite el. paštą');
    expect(fieldText(app, 'Slaptažodis')).toContain('Įveskite slaptažodį');
    app.http.verify();
  });

  it('sends the name, email and password without a token and disables the button while waiting', async () => {
    const app = await openInvitation();
    await type(app, 'Vardas', '  Mantas Klientas ');
    await type(app, 'El. paštas', ' klientas@plates.example ');
    await type(app, 'Slaptažodis', PASSWORD);
    await click(app, 'Prisijungti prie sporto salės');

    const accept = app.http.expectOne(ACCEPT_URL);
    expect(accept.request.method).toBe('POST');
    expect(accept.request.headers.has('Authorization')).toBe(false);
    expect(sentBody(accept)).toEqual({ name: 'Mantas Klientas', email: 'klientas@plates.example', password: PASSWORD });
    expect(button(app, 'Prisijungti prie sporto salės').disabled).toBe(true);
  });

  it("shows a 400's field errors under their fields and enables the button again", async () => {
    const app = await openInvitation();
    await fillForm(app);
    await click(app, 'Prisijungti prie sporto salės');

    await respond(
      app,
      app.http.expectOne(ACCEPT_URL),
      {
        status: 400,
        errors: {
          name: ['Vardas negali būti ilgesnis nei 100 simbolių'],
          email: ['Šis el. paštas jau naudojamas'],
          password: ['Slaptažodis turi būti bent 8 simbolių'],
        },
      },
      400,
    );

    expect(fieldText(app, 'Vardas')).toContain('Vardas negali būti ilgesnis nei 100 simbolių');
    expect(fieldText(app, 'El. paštas')).toContain('Šis el. paštas jau naudojamas');
    expect(fieldText(app, 'Slaptažodis')).toContain('Slaptažodis turi būti bent 8 simbolių');
    expect(button(app, 'Prisijungti prie sporto salės').disabled).toBe(false);
    expect(sessionStorage.length).toBe(0);
  });

  it('stores the token as a login does and asks GET /api/me with it', async () => {
    const app = await openInvitation();
    await fillForm(app);
    await click(app, 'Prisijungti prie sporto salės');

    await respond(app, app.http.expectOne(ACCEPT_URL), { token: 'new-client-token', expiresAt: FUTURE });

    const me = app.http.expectOne('/api/me');
    expect(me.request.headers.get('Authorization')).toBe('Bearer new-client-token');
    await respond(app, me, clientMe);

    expect(app.router.url).toBe('/workout');
    expect(visibleText(app)).toContain('Mantas Klientas');
    expect(JSON.parse(sessionStorage.getItem('plates.session') ?? '{}').token).toBe('new-client-token');
  });

  it.each([
    ['a client', clientMe, '/workout'],
    ['a coach', coachMe, '/clients'],
    ['a coach who is also the owner', coachOwnerMe, '/clients'],
    ['an owner', ownerMe, '/gym'],
  ])('takes %s to their start page', async (_, me, startPage) => {
    const app = await openInvitation({ ...clientLookup, roles: me.roles });
    await fillForm(app);
    await click(app, 'Prisijungti prie sporto salės');

    await respond(app, app.http.expectOne(ACCEPT_URL), { token: 'new-token', expiresAt: FUTURE });
    await respond(app, app.http.expectOne('/api/me'), me);

    expect(app.router.url).toBe(startPage);
  });

  it("works in a tab signed in as someone else, and accepting replaces that session", async () => {
    const app = await signInAs(coachMe, 'coach-token');
    await app.router.navigateByUrl(`/invite/${TOKEN}`);
    await settle(app);

    const lookup = app.http.expectOne(LOOKUP_URL);
    expect(lookup.request.headers.has('Authorization')).toBe(false);
    await respond(app, lookup, clientLookup);
    await fillForm(app);
    await click(app, 'Prisijungti prie sporto salės');

    const accept = app.http.expectOne(ACCEPT_URL);
    expect(accept.request.headers.has('Authorization')).toBe(false);
    await respond(app, accept, { token: 'new-client-token', expiresAt: FUTURE });
    const me = app.http.expectOne('/api/me');
    expect(me.request.headers.get('Authorization')).toBe('Bearer new-client-token');
    await respond(app, me, clientMe);

    expect(app.router.url).toBe('/workout');
    expect(visibleText(app)).toContain('Mantas Klientas');
    expect(visibleText(app)).not.toContain('Tomas Treneris');
  });

  it('works in a tab whose session has expired, without sending it to login', async () => {
    sessionStorage.setItem(
      'plates.session',
      JSON.stringify({
        token: 'expired-token',
        expiresAt: '2000-01-01T00:00:00+00:00',
        user: { displayName: 'Tomas Treneris', roles: ['coach'] },
      }),
    );

    const app = await openInvitation();

    expect(app.router.url).toBe(`/invite/${TOKEN}`);
    expect(visibleText(app)).toContain('Kvietimas į Plates demonstracinis klubas');
  });

  it.each([
    [404, 'Kvietimas nerastas'],
    [409, 'Kvietimas jau panaudotas'],
    [410, 'Kvietimas atšauktas'],
  ])("shows the server's message and no form when accepting answers %i (%s)", async (status, detail) => {
    const app = await openInvitation();
    await fillForm(app);
    await click(app, 'Prisijungti prie sporto salės');

    await respond(app, app.http.expectOne(ACCEPT_URL), { status, detail }, status);

    expect(visibleText(app)).toContain(detail);
    expect(hasForm(app)).toBe(false);
    expect(sessionStorage.length).toBe(0);
  });

  it('says the account was created and links to login when GET /api/me fails after joining', async () => {
    const app = await openInvitation();
    await fillForm(app);
    await click(app, 'Prisijungti prie sporto salės');

    await respond(app, app.http.expectOne(ACCEPT_URL), { token: 'new-client-token', expiresAt: FUTURE });
    await failNetwork(app, app.http.expectOne('/api/me'));

    expect(visibleText(app)).toContain('Paskyra sukurta. Prisijunkite su savo el. paštu ir slaptažodžiu.');
    const link = Array.from(app.root.querySelectorAll('a')).find((a) => a.textContent?.trim() === 'Prisijungti');
    expect(link?.getAttribute('href')).toBe('/login');
    expect(hasForm(app)).toBe(false);
    expect(sessionStorage.length).toBe(0);
  });
});
