import { click, respond, respondCreated, sentBody, visibleText } from '../../testing/app-harness';
import { openClientList } from '../../testing/coach-pages';
import { clientLink, INVITATIONS_URL, LIMIT_REACHED, limitProblem } from '../../testing/gym-fixtures';

describe("Client list: the coach's client invitation", () => {
  afterEach(() => sessionStorage.clear());

  it('sends POST /api/invitations { role: "client" } without a coach and shows the link with „Kopijuoti“', async () => {
    const app = await openClientList();

    await click(app, 'Pakviesti klientą');

    const create = app.http.expectOne(INVITATIONS_URL);
    expect(create.request.method).toBe('POST');
    expect(sentBody(create)).toEqual({ role: 'client' });
    await respondCreated(app, create, clientLink);

    expect(visibleText(app)).toContain('Kliento kvietimo nuoroda');
    expect(visibleText(app)).toContain('http://localhost/invite/client-token-1');
    expect(visibleText(app)).toContain('Kopijuoti');
  });

  it("shows the limit's message when the invitation is refused", async () => {
    const app = await openClientList();

    await click(app, 'Pakviesti klientą');
    await respond(app, app.http.expectOne(INVITATIONS_URL), limitProblem, 400);

    expect(visibleText(app)).toContain(LIMIT_REACHED);
    expect(visibleText(app)).not.toContain('Kliento kvietimo nuoroda');
  });
});
