import { TestBed } from '@angular/core/testing';
import { AccountsClient } from '../api/plates-api';
import { click, respond, settle, signInAs, startApp, visibleText } from '../../testing/app-harness';
import { clientMe, coachOwnerMe, ownerMe } from '../../testing/fixtures';

const expiredNotice = 'Sesija baigėsi. Prisijunkite iš naujo.';

describe('Session and role routing', () => {
  afterEach(() => {
    vi.useRealTimers();
    sessionStorage.clear();
  });

  it("shows the user's name and Gym in the header", async () => {
    const app = await signInAs(clientMe);

    expect(visibleText(app)).toContain('Mantas Klientas');
    expect(visibleText(app)).toContain('Plates demonstracinis klubas');
  });

  it('signs out with „Atsijungti“: the session is cleared and the login page opens', async () => {
    const app = await signInAs(coachOwnerMe);

    await click(app, 'Atsijungti');

    expect(app.router.url).toBe('/login');
    expect(sessionStorage.length).toBe(0);
    expect(visibleText(app)).not.toContain('Rūta Trenerė');

    await app.router.navigateByUrl('/clients');
    await settle(app);
    expect(app.router.url).toBe('/login');
  });

  it.each(['/', '/workout', '/clients', '/welcome', '/nowhere'])(
    'sends a signed-out user opening %s to the login page',
    async (url) => {
      const app = await startApp(url);

      expect(app.router.url).toBe('/login');
      app.http.verify();
    },
  );

  it.each([
    { who: 'a client', me: clientMe, url: '/clients', startPage: '/workout' },
    { who: 'a client', me: clientMe, url: '/welcome', startPage: '/workout' },
    { who: 'a client', me: clientMe, url: '/nowhere', startPage: '/workout' },
    { who: 'a coach', me: coachOwnerMe, url: '/workout', startPage: '/clients' },
    { who: 'a coach', me: coachOwnerMe, url: '/', startPage: '/clients' },
    { who: 'an owner without the coach role', me: ownerMe, url: '/clients', startPage: '/welcome' },
  ])('sends $who opening $url to their own start page $startPage', async ({ me, url, startPage }) => {
    const app = await signInAs(me);

    await app.router.navigateByUrl(url);
    await settle(app);

    expect(app.router.url).toBe(startPage);
  });

  it('signs the user out on a 401 from any request other than login', async () => {
    const app = await signInAs(clientMe);

    TestBed.inject(AccountsClient).me().subscribe({ error: () => undefined });
    await respond(app, app.http.expectOne('/api/me'), { status: 401 }, 401);

    expect(app.router.url).toBe('/login');
    expect(visibleText(app)).toContain(expiredNotice);
    expect(sessionStorage.length).toBe(0);
  });

  it('signs the user out when a page opens after the token expired', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-12-06T17:00:00+00:00'));
    const app = await signInAs(coachOwnerMe, 'coach-token', '2026-12-06T18:00:00+00:00');
    vi.setSystemTime(new Date('2026-12-06T18:00:01+00:00'));

    await app.router.navigateByUrl('/clients');
    await settle(app);

    expect(app.router.url).toBe('/login');
    expect(visibleText(app)).toContain(expiredNotice);
    expect(sessionStorage.length).toBe(0);
  });

  it('signs the user out and sends nothing when a request starts after the token expired', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-12-06T17:00:00+00:00'));
    const app = await signInAs(clientMe, 'client-token', '2026-12-06T18:00:00+00:00');
    vi.setSystemTime(new Date('2026-12-06T18:00:01+00:00'));

    TestBed.inject(AccountsClient).me().subscribe({ error: () => undefined });
    await settle(app);

    app.http.expectNone('/api/me');
    expect(app.router.url).toBe('/login');
    expect(visibleText(app)).toContain(expiredNotice);
  });

  it('keeps the user signed in after a reload in the same tab, without asking the API again', async () => {
    await signInAs(clientMe);

    const reloaded = await startApp('/');

    expect(reloaded.router.url).toBe('/workout');
    expect(visibleText(reloaded)).toContain('Mantas Klientas');
    expect(visibleText(reloaded)).toContain('Plates demonstracinis klubas');
    reloaded.http.expectOne('/api/me/targets');
    reloaded.http.verify();
  });

  it('sends the stored token after a reload', async () => {
    await signInAs(clientMe, 'stored-token');
    const reloaded = await startApp('/');

    TestBed.inject(AccountsClient).me().subscribe();

    expect(reloaded.http.expectOne('/api/me').request.headers.get('Authorization')).toBe('Bearer stored-token');
  });
});
