import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { signInAs } from '../../testing/app-harness';
import { coachOwnerMe } from '../../testing/fixtures';

describe('The token on invitation requests', () => {
  afterEach(() => sessionStorage.clear());

  // Only the lookup and accept of a link are public; the inviter's calls on the same path keep the token.
  it.each([
    ['GET', '/api/invitations'],
    ['POST', '/api/invitations'],
    ['DELETE', '/api/invitations/0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a10'],
  ])('sends the token with %s %s', async (method, url) => {
    const app = await signInAs(coachOwnerMe, 'owner-token');

    TestBed.inject(HttpClient).request(method, url, { body: method === 'POST' ? {} : null }).subscribe();

    const sent = app.http.expectOne({ method, url });
    expect(sent.request.headers.get('Authorization')).toBe('Bearer owner-token');
  });
});
