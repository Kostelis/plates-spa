import { click, FUTURE, PASSWORD, respond, settle, signInAs, startApp, type, visibleText } from '../../testing/app-harness';
import { clientMe } from '../../testing/fixtures';

const expiredNotice = 'Sesija baigėsi. Prisijunkite iš naujo.';

describe('The session expiry notice on the login page', () => {
  afterEach(() => {
    vi.useRealTimers();
    sessionStorage.clear();
  });

  it('is replaced by the login error when the next attempt fails: a wrong password shows only its own message', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-12-06T17:00:00+00:00'));
    const app = await signInAs(clientMe, 'client-token', '2026-12-06T18:00:00+00:00');
    vi.setSystemTime(new Date('2026-12-06T18:00:01+00:00'));
    await app.router.navigateByUrl('/workout');
    await settle(app);
    expect(visibleText(app)).toContain(expiredNotice);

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
    expect(visibleText(app)).not.toContain(expiredNotice);
  });

  it('is not shown when GET /me answers 401 right after a successful login: only the login error is', async () => {
    const app = await startApp('/login');
    await type(app, 'El. paštas', 'klientas@plates.example');
    await type(app, 'Slaptažodis', PASSWORD);
    await click(app, 'Prisijungti');
    await respond(app, app.http.expectOne('/api/auth/login'), { token: 'client-token', expiresAt: FUTURE });

    await respond(app, app.http.expectOne('/api/me'), { status: 401 }, 401);

    expect(app.router.url).toBe('/login');
    expect(visibleText(app)).toContain('Nepavyko susisiekti su serveriu. Bandykite dar kartą.');
    expect(visibleText(app)).not.toContain(expiredNotice);
    expect(sessionStorage.length).toBe(0);
  });
});
