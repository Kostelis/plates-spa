import {
  button,
  click,
  failNetwork,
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
import { clientMe, coachMe, coachOwnerMe, ownerMe, platformAdminMe } from '../../testing/fixtures';

describe('Signing in', () => {
  afterEach(() => sessionStorage.clear());

  it('sends the email and password to POST /api/auth/login, then GET /api/me with the token', async () => {
    const app = await startApp('/login');
    await type(app, 'El. paštas', 'klientas@plates.example');
    await type(app, 'Slaptažodis', PASSWORD);
    await click(app, 'Prisijungti');

    const login = app.http.expectOne('/api/auth/login');
    expect(login.request.method).toBe('POST');
    expect(sentBody(login)).toEqual({ email: 'klientas@plates.example', password: PASSWORD });
    expect(login.request.headers.has('Authorization')).toBe(false);
    await respond(app, login, { token: 'client-token', expiresAt: FUTURE });

    const me = app.http.expectOne('/api/me');
    expect(me.request.method).toBe('GET');
    expect(me.request.headers.get('Authorization')).toBe('Bearer client-token');
    await respond(app, me, clientMe);
    app.http.expectOne('/api/me/targets');
    app.http.verify();
  });

  it('takes a client to the workout page', async () => {
    const app = await signInAs(clientMe);

    expect(app.router.url).toBe('/workout');
  });

  it.each([
    ['a coach', coachMe],
    ['a coach who is also the owner', coachOwnerMe],
  ])('takes %s to the client list', async (_, me) => {
    const app = await signInAs(me);

    expect(app.router.url).toBe('/clients');
  });

  it.each([
    ['an owner without the coach role', ownerMe],
    ['a platform administrator', platformAdminMe],
  ])('takes %s to the page saying there are no pages for the role yet', async (_, me) => {
    const app = await signInAs(me);

    expect(app.router.url).toBe('/welcome');
    expect(visibleText(app)).toContain('Šiam vaidmeniui prototipe puslapių dar nėra.');
    expect(button(app, 'Atsijungti')).toBeTruthy();
  });

  it("shows the server's message on a 401 and stores nothing", async () => {
    const app = await startApp('/login');
    await type(app, 'El. paštas', 'klientas@plates.example');
    await type(app, 'Slaptažodis', 'wrong-password');
    await click(app, 'Prisijungti');

    await respond(
      app,
      app.http.expectOne('/api/auth/login'),
      { status: 401, detail: 'Neteisingas el. paštas arba slaptažodis' },
      401,
    );

    expect(visibleText(app)).toContain('Neteisingas el. paštas arba slaptažodis');
    expect(app.router.url).toBe('/login');
    expect(sessionStorage.length).toBe(0);
    app.http.verify();
  });

  it('asks for the email and sends nothing when it is empty', async () => {
    const app = await startApp('/login');
    await type(app, 'Slaptažodis', PASSWORD);
    await click(app, 'Prisijungti');

    expect(visibleText(app)).toContain('Įveskite el. paštą');
    app.http.verify();
  });

  it('asks for the password and sends nothing when it is empty', async () => {
    const app = await startApp('/login');
    await type(app, 'El. paštas', 'klientas@plates.example');
    await click(app, 'Prisijungti');

    expect(visibleText(app)).toContain('Įveskite slaptažodį');
    app.http.verify();
  });

  it('disables the button while the login request runs', async () => {
    const app = await startApp('/login');
    await type(app, 'El. paštas', 'klientas@plates.example');
    await type(app, 'Slaptažodis', 'wrong-password');
    await click(app, 'Prisijungti');

    expect(button(app, 'Prisijungti').disabled).toBe(true);

    await respond(
      app,
      app.http.expectOne('/api/auth/login'),
      { status: 401, detail: 'Neteisingas el. paštas arba slaptažodis' },
      401,
    );
    await settle(app);

    expect(button(app, 'Prisijungti').disabled).toBe(false);
  });

  it('says the server cannot be reached when the request fails', async () => {
    const app = await startApp('/login');
    await type(app, 'El. paštas', 'klientas@plates.example');
    await type(app, 'Slaptažodis', PASSWORD);
    await click(app, 'Prisijungti');

    await failNetwork(app, app.http.expectOne('/api/auth/login'));

    expect(visibleText(app)).toContain('Nepavyko susisiekti su serveriu. Bandykite dar kartą.');
    expect(sessionStorage.length).toBe(0);
  });
});
