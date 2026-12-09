import { failNetwork, respond, settle, signInAs, visibleText } from '../../testing/app-harness';
import { IEVA_ID, MANTAS_ID, serverErrorProblem } from '../../testing/coach-fixtures';
import {
  clickLink,
  clientRowText,
  decisionsUrl,
  isHighlighted,
  link,
  openClientList,
  rowLink,
  stuckCell,
} from '../../testing/coach-pages';
import { coachOwnerMe } from '../../testing/fixtures';
import { UNREACHABLE } from '../api/api-errors';

describe('Client list (coach)', () => {
  afterEach(() => sessionStorage.clear());

  it('sends GET /api/clients with the token', async () => {
    const app = await signInAs(coachOwnerMe, 'coach-token');

    const request = app.http.expectOne('/api/clients');
    expect(request.request.method).toBe('GET');
    expect(request.request.headers.get('Authorization')).toBe('Bearer coach-token');
  });

  it('shows each client with the program name or „Programa nepriskirta“ and the Stuck count under „Įstrigę pratimai“', async () => {
    const app = await openClientList();

    expect(visibleText(app)).toContain('Įstrigę pratimai');
    expect(clientRowText(app, 'Mantas Klientas')).toContain('Jėga A');
    expect(stuckCell(app, 'Mantas Klientas').textContent?.trim()).toBe('1');
    expect(clientRowText(app, 'Ieva Klientė')).toContain('Programa nepriskirta');
    expect(stuckCell(app, 'Ieva Klientė').textContent?.trim()).toBe('0');
  });

  it('highlights a Stuck count above zero and not a zero', async () => {
    const app = await openClientList();

    expect(isHighlighted(stuckCell(app, 'Mantas Klientas'))).toBe(true);
    expect(isHighlighted(stuckCell(app, 'Ieva Klientė'))).toBe(false);
  });

  it('shows „Klientų dar nėra“ for an empty list', async () => {
    const app = await openClientList([]);

    expect(visibleText(app)).toContain('Klientų dar nėra');
  });

  it("links each client's name to /clients/{clientId} and opens their decisions", async () => {
    const app = await openClientList();

    expect(link(app, 'Mantas Klientas').getAttribute('href')).toBe(`/clients/${MANTAS_ID}`);
    expect(link(app, 'Ieva Klientė').getAttribute('href')).toBe(`/clients/${IEVA_ID}`);

    await clickLink(app, 'Mantas Klientas');

    expect(app.router.url).toBe(`/clients/${MANTAS_ID}`);
    app.http.expectOne(decisionsUrl(MANTAS_ID));
  });

  it("has „Keisti programą“ in each row, linking to /clients/{clientId}/program, and opens the client's assignment", async () => {
    const app = await openClientList();

    expect(rowLink(app, 'Mantas Klientas', 'Keisti programą').getAttribute('href')).toBe(`/clients/${MANTAS_ID}/program`);
    expect(rowLink(app, 'Ieva Klientė', 'Keisti programą').getAttribute('href')).toBe(`/clients/${IEVA_ID}/program`);

    rowLink(app, 'Mantas Klientas', 'Keisti programą').click();
    await settle(app);

    expect(app.router.url).toBe(`/clients/${MANTAS_ID}/program`);
    app.http.expectOne('/api/clients');
    app.http.expectOne('/api/programs');
  });

  it('shows „Kraunama…“ and no table until GET /api/clients is answered', async () => {
    const app = await signInAs(coachOwnerMe);

    app.http.expectOne('/api/clients');
    expect(visibleText(app)).toContain('Kraunama…');
    expect(app.root.querySelector('table')).toBeNull();
  });

  it.each([
    ['a network error', 'network'],
    ['a 500', '500'],
  ])('shows „Nepavyko susisiekti su serveriu…“ and no table on %s', async (_, failure) => {
    const app = await signInAs(coachOwnerMe);
    const request = app.http.expectOne('/api/clients');

    if (failure === 'network') {
      await failNetwork(app, request);
    } else {
      await respond(app, request, serverErrorProblem, 500);
    }

    expect(visibleText(app)).toContain(UNREACHABLE);
    expect(visibleText(app)).not.toContain('Kraunama…');
    expect(app.root.querySelector('table')).toBeNull();
  });
});
