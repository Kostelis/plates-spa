import { MeResponse } from './api/plates-api';
import { AppHarness, settle, signInAs, startApp } from '../testing/app-harness';
import { clientMe, coachMe, coachOwnerMe, ownerMe, platformAdminMe } from '../testing/fixtures';

/** The header's page links, in order. */
function headerLinks(app: AppHarness): string[] {
  return Array.from(app.root.querySelectorAll('header nav a')).map((a) => a.textContent?.trim() ?? '');
}

/** The header link marked as the current page, or null. */
function currentLink(app: AppHarness): string | null {
  const marked = Array.from(app.root.querySelectorAll('header nav a[aria-current="page"]'));
  expect(marked.length).toBeLessThanOrEqual(1);
  return marked[0]?.textContent?.trim() ?? null;
}

async function open(app: AppHarness, url: string): Promise<void> {
  await app.router.navigateByUrl(url);
  await settle(app);
}

const roles: { who: string; me: MeResponse; startPage: string; links: string[] }[] = [
  { who: 'a client', me: clientMe, startPage: '/workout', links: ['Treniruotė'] },
  { who: 'a coach', me: coachMe, startPage: '/clients', links: ['Klientai', 'Programos'] },
  { who: 'an owner who is also a coach', me: coachOwnerMe, startPage: '/clients', links: ['Klientai', 'Programos', 'Sporto salė'] },
  { who: 'an owner without the coach role', me: ownerMe, startPage: '/gym', links: ['Sporto salė'] },
  { who: 'a platform administrator', me: platformAdminMe, startPage: '/admin/gyms', links: ['Sporto salės'] },
];

describe('Role navigation and start pages', () => {
  afterEach(() => sessionStorage.clear());

  describe.each(roles)('$who', ({ me, startPage, links }) => {
    it(`lands on ${startPage} after login`, async () => {
      const app = await signInAs(me);

      expect(app.router.url).toBe(startPage);
    });

    it.each(['/', '/nowhere'])(`is sent from %s to ${startPage}`, async (url) => {
      const app = await signInAs(me);

      await open(app, url);

      expect(app.router.url).toBe(startPage);
    });

    it(`sees the header links ${links.join(', ')}`, async () => {
      const app = await signInAs(me);

      expect(headerLinks(app)).toEqual(links);
    });
  });

  it.each([
    { who: 'a client', me: clientMe, url: '/gym', startPage: '/workout' },
    { who: 'a client', me: clientMe, url: '/programs', startPage: '/workout' },
    { who: 'a coach', me: coachMe, url: '/gym', startPage: '/clients' },
    { who: 'a coach', me: coachMe, url: '/admin/gyms', startPage: '/clients' },
    { who: 'an owner without the coach role', me: ownerMe, url: '/clients', startPage: '/gym' },
    { who: 'an owner without the coach role', me: ownerMe, url: '/programs', startPage: '/gym' },
    { who: 'an owner without the coach role', me: ownerMe, url: '/workout', startPage: '/gym' },
    { who: 'a platform administrator', me: platformAdminMe, url: '/clients', startPage: '/admin/gyms' },
    { who: 'a platform administrator', me: platformAdminMe, url: '/gym', startPage: '/admin/gyms' },
  ])('sends $who opening $url to their own start page $startPage', async ({ me, url, startPage }) => {
    const app = await signInAs(me);

    await open(app, url);

    expect(app.router.url).toBe(startPage);
  });

  it.each([
    { url: '/clients', heading: 'Klientai' },
    { url: '/programs', heading: 'Programos' },
    { url: '/gym', heading: 'Sporto salė' },
  ])('lets an owner who is also a coach open $url', async ({ url, heading }) => {
    const app = await signInAs(coachOwnerMe);

    await open(app, url);

    expect(app.router.url).toBe(url);
    expect(app.root.querySelector('main h1')?.textContent?.trim()).toBe(heading);
  });

  it('shows the heading of the administrator page', async () => {
    const app = await signInAs(platformAdminMe);

    expect(app.root.querySelector('main h1')?.textContent?.trim()).toBe('Sporto salės');
  });

  it.each(['/gym', '/admin/gyms', '/programs'])('sends a signed-out user opening %s to the login page', async (url) => {
    const app = await startApp(url);

    expect(app.router.url).toBe('/login');
    app.http.verify();
  });

  it("marks the current page's link", async () => {
    const app = await signInAs(coachOwnerMe);
    expect(currentLink(app)).toBe('Klientai');

    await open(app, '/programs');
    expect(currentLink(app)).toBe('Programos');

    await open(app, '/gym');
    expect(currentLink(app)).toBe('Sporto salė');
  });

  it('marks the client list link on a client of the list', async () => {
    const app = await signInAs(coachOwnerMe);

    await open(app, '/clients/0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a02');

    expect(currentLink(app)).toBe('Klientai');
  });

  it('opens a page from its header link', async () => {
    const app = await signInAs(coachOwnerMe);

    const link = Array.from(app.root.querySelectorAll<HTMLAnchorElement>('header nav a')).find(
      (a) => a.textContent?.trim() === 'Sporto salė',
    );
    link?.click();
    await settle(app);

    expect(app.router.url).toBe('/gym');
  });
});
