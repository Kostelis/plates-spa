import { TestRequest } from '@angular/common/http/testing';
import { AppHarness, failNetwork, respond, settle, signInAs, visibleText } from '../../testing/app-harness';
import {
  CLIENT_NOT_FOUND,
  limitWorkout,
  MANTAS_ID,
  notFoundProblem,
  section7Clients,
  section7Decisions,
  serverErrorProblem,
} from '../../testing/coach-fixtures';
import {
  clickLink,
  clientRowText,
  decisionsUrl,
  isHighlighted,
  openClientList,
  openDecisions,
  outcomeBlock,
  outcomeText,
  workoutSections,
} from '../../testing/coach-pages';
import { clientMe } from '../../testing/fixtures';
import { REASONS } from '../../testing/workout-fixtures';
import { restoreTimeZone, useTimeZone } from '../../testing/workout-page';
import { DecisionCode } from '../api/plates-api';
import { UNREACHABLE } from '../api/api-errors';

const BACK = '← Visi klientai';

/** Opens the demo client's decisions from the list and leaves both requests unanswered. */
async function openPending(): Promise<{ app: AppHarness; decisions: TestRequest; clients: TestRequest }> {
  const app = await openClientList();
  await clickLink(app, 'Mantas Klientas');
  return { app, decisions: app.http.expectOne(decisionsUrl(MANTAS_ID)), clients: app.http.expectOne('/api/clients') };
}

type Answer = 'ok' | 'network' | '500' | '404';

async function answer(app: AppHarness, request: TestRequest, how: Answer, body: unknown): Promise<void> {
  if (how === 'ok') {
    await respond(app, request, body);
  } else if (how === 'network') {
    await failNetwork(app, request);
  } else if (how === '500') {
    await respond(app, request, serverErrorProblem, 500);
  } else {
    await respond(app, request, notFoundProblem, 404);
  }
}

describe("A client's decisions (coach)", () => {
  afterEach(() => {
    restoreTimeZone();
    sessionStorage.clear();
  });

  it("sends GET /api/clients/{id}/decisions and GET /api/clients with the token and shows the client's name", async () => {
    const { app, decisions, clients } = await openPending();

    expect(decisions.request.method).toBe('GET');
    expect(decisions.request.headers.get('Authorization')).toBe('Bearer signed-in-token');
    expect(clients.request.method).toBe('GET');
    expect(clients.request.headers.get('Authorization')).toBe('Bearer signed-in-token');
    await respond(app, clients, section7Clients);
    await respond(app, decisions, section7Decisions);

    expect(app.root.querySelector('h1')?.textContent?.trim()).toBe('Mantas Klientas');
  });

  it('shows „Kraunama…“ and no history until both requests are answered', async () => {
    const { app, clients } = await openPending();
    expect(visibleText(app)).toContain('Kraunama…');

    await respond(app, clients, section7Clients);

    expect(visibleText(app)).toContain('Kraunama…');
    expect(workoutSections(app)).toHaveLength(0);
  });

  it("shows the workouts in the API's order, newest first, each with its date", async () => {
    const app = await openDecisions();

    const sections = workoutSections(app);
    expect(sections).toHaveLength(2);
    expect(sections[0]).toContain('2026 m. gruodžio 6 d.');
    expect(sections[1]).toContain('2026 m. gruodžio 5 d.');
  });

  it("shows the later workout's exercises with new Target, decision, reason, Failure counter and Record", async () => {
    const app = await openDecisions();

    const squat = outcomeText(app, 0, 'Pritūpimas');
    expect(squat).toContain('Kitas tikslas: 65 kg');
    expect(squat).toContain('DIDINTI');
    expect(squat).toContain(REASONS[DecisionCode.Increase]);
    expect(squat).toContain('Nesėkmių iš eilės: 0');
    expect(squat).toContain('Rekordas: 76,0 kg');

    const bench = outcomeText(app, 0, 'Spaudimas gulint');
    expect(bench).toContain('Kitas tikslas: 42,5 kg');
    expect(bench).toContain('MAŽINTI');
    expect(bench).toContain(REASONS[DecisionCode.Deload]);
    expect(bench).toContain('Nesėkmių iš eilės: 0');
    expect(bench).toContain('Rekordas: 58,6 kg');
  });

  it("shows the earlier workout's exercises below, with its own Targets, decisions, Failure counter and Records", async () => {
    const app = await openDecisions();

    const squat = outcomeText(app, 1, 'Pritūpimas');
    expect(squat).toContain('Kitas tikslas: 60 kg');
    expect(squat).toContain('IŠLAIKYTI');
    expect(squat).toContain(REASONS[DecisionCode.Hold]);
    expect(squat).toContain('Nesėkmių iš eilės: 0');
    expect(squat).toContain('Rekordas: 74,0 kg');

    const bench = outcomeText(app, 1, 'Spaudimas gulint');
    expect(bench).toContain('Kitas tikslas: 47,5 kg');
    expect(bench).toContain('NESĖKMĖ');
    expect(bench).toContain(REASONS[DecisionCode.Failure]);
    expect(bench).toContain('Nesėkmių iš eilės: 1');
    expect(bench).toContain('Rekordas: 58,6 kg');
  });

  it('highlights a Limit row and not the other rows', async () => {
    const app = await openDecisions([limitWorkout]);

    expect(outcomeText(app, 0, 'Pritūpimas')).toContain('Kitas tikslas: 500 kg');
    expect(outcomeText(app, 0, 'Pritūpimas')).toContain('RIBA');
    expect(outcomeText(app, 0, 'Pritūpimas')).toContain(REASONS[DecisionCode.Limit]);
    expect(isHighlighted(outcomeBlock(app, 0, 'Pritūpimas'))).toBe(true);
    expect(isHighlighted(outcomeBlock(app, 0, 'Spaudimas gulint'))).toBe(false);
  });

  it('shows „Rekordo dar nėra“ for an exercise without a Record', async () => {
    const app = await openDecisions([limitWorkout]);

    expect(outcomeText(app, 0, 'Spaudimas gulint')).toContain('Rekordo dar nėra');
    expect(outcomeText(app, 0, 'Spaudimas gulint')).not.toContain('Rekordas:');
  });

  it('shows „Treniruočių dar nėra“ for a client without workouts', async () => {
    const app = await openDecisions([]);

    expect(app.root.querySelector('h1')?.textContent?.trim()).toBe('Mantas Klientas');
    expect(visibleText(app)).toContain('Treniruočių dar nėra');
    expect(workoutSections(app)).toHaveLength(0);
  });

  it("shows the API's „Klientas nerastas“ and no history on a 404", async () => {
    const { app, decisions, clients } = await openPending();

    await respond(app, clients, section7Clients);
    await respond(app, decisions, notFoundProblem, 404);

    expect(visibleText(app)).toContain(CLIENT_NOT_FOUND);
    expect(visibleText(app)).not.toContain('Mantas Klientas');
    expect(visibleText(app)).not.toContain('Kraunama…');
    expect(workoutSections(app)).toHaveLength(0);
  });

  // The list is answered first in every case, so the decisions error winning does not depend on which answer comes first.
  it.each<{ when: string; list: Answer; decisions: Answer; shows: string }>([
    { when: 'decisions gets a network error', list: 'ok', decisions: 'network', shows: UNREACHABLE },
    { when: 'decisions gets a 500', list: 'ok', decisions: '500', shows: UNREACHABLE },
    { when: 'only the list fails', list: 'network', decisions: 'ok', shows: UNREACHABLE },
    { when: 'both fail: the decisions error wins', list: '500', decisions: '404', shows: CLIENT_NOT_FOUND },
  ])('shows the error and no history when $when', async ({ list, decisions: decisionsAnswer, shows }) => {
    const { app, decisions, clients } = await openPending();

    await answer(app, clients, list, section7Clients);
    await answer(app, decisions, decisionsAnswer, section7Decisions);

    expect(visibleText(app)).toContain(shows);
    if (shows === CLIENT_NOT_FOUND) {
      expect(visibleText(app)).not.toContain(UNREACHABLE);
    }
    expect(visibleText(app)).not.toContain('Mantas Klientas');
    expect(visibleText(app)).not.toContain('Kraunama…');
    expect(workoutSections(app)).toHaveLength(0);
  });

  it('returns to the list with „← Visi klientai“', async () => {
    const app = await openDecisions();

    await clickLink(app, BACK);

    expect(app.router.url).toBe('/clients');
    await respond(app, app.http.expectOne('/api/clients'), section7Clients);
    expect(clientRowText(app, 'Mantas Klientas')).toContain('Jėga A');
  });

  it('shows the workout date unshifted in a time zone behind UTC', async () => {
    useTimeZone('America/New_York');
    const app = await openDecisions();

    const sections = workoutSections(app);
    expect(sections[0]).toContain('2026 m. gruodžio 6 d.');
    expect(sections[1]).toContain('2026 m. gruodžio 5 d.');
  });

  it("sends a client opening /clients/{id} to their workout page without requesting a coach's data", async () => {
    const app = await signInAs(clientMe);

    await app.router.navigateByUrl(`/clients/${MANTAS_ID}`);
    await settle(app);
    await respond(app, app.http.expectOne('/api/me/targets'), []);

    expect(app.router.url).toBe('/workout');
    app.http.expectNone('/api/clients');
    app.http.expectNone(decisionsUrl(MANTAS_ID));
  });
});
