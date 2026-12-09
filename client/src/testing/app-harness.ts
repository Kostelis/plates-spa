// The one test seam: the real app (router, generated API clients, interceptor, guards) with
// HttpTestingController standing in for the API. Tests act on the DOM and assert requests and visible text.
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { appConfig } from '../app/app.config';
import { App } from '../app/app';
import { MeResponse } from '../app/api/plates-api';

export interface AppHarness {
  fixture: ComponentFixture<App>;
  router: Router;
  http: HttpTestingController;
  root: HTMLElement;
}

/** A fresh app (as after a reload: sessionStorage is kept) navigated to `url`. */
export async function startApp(url: string): Promise<AppHarness> {
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
  const fixture = TestBed.createComponent(App);
  const app: AppHarness = {
    fixture,
    router: TestBed.inject(Router),
    http: TestBed.inject(HttpTestingController),
    root: fixture.nativeElement as HTMLElement,
  };
  await app.router.navigateByUrl(url);
  await settle(app);
  return app;
}

/** Lets pending navigations, the generated client's blob reading (FileReader) and rendering finish. */
export async function settle(app: AppHarness): Promise<void> {
  for (let i = 0; i < 4; i++) {
    await new Promise((resolve) => setTimeout(resolve));
    await app.fixture.whenStable();
  }
}

/** Answers a request the way the API does; the generated client reads every body as a Blob. */
export async function respond(app: AppHarness, request: TestRequest, body: unknown, status = 200): Promise<void> {
  const blob = new Blob([JSON.stringify(body)], {
    type: status >= 400 ? 'application/problem+json' : 'application/json',
  });
  if (status >= 400) {
    request.flush(blob, { status, statusText: 'Error' });
  } else {
    request.flush(blob);
  }
  await settle(app);
}

/** A 201 Created answer (`respond` answers successes with 200, which the generated client rejects for a POST that creates). */
export async function respondCreated(app: AppHarness, request: TestRequest, body: unknown): Promise<void> {
  request.flush(new Blob([JSON.stringify(body)], { type: 'application/json' }), { status: 201, statusText: 'Created' });
  await settle(app);
}

/** A 204 No Content answer, as DELETE sends. */
export async function respondNoContent(app: AppHarness, request: TestRequest): Promise<void> {
  request.flush(null, { status: 204, statusText: 'No Content' });
  await settle(app);
}

/** A lost connection: Angular reports it as status 0. */
export async function failNetwork(app: AppHarness, request: TestRequest): Promise<void> {
  request.error(new ProgressEvent('error'));
  await settle(app);
}

/** The request body as sent; the generated client sends JSON text. */
export function sentBody(request: TestRequest): unknown {
  return JSON.parse(request.request.body as string);
}

export function visibleText(app: AppHarness): string {
  return (app.root.textContent ?? '').replace(/\s+/g, ' ').trim();
}

export function field(app: AppHarness, label: string): HTMLInputElement {
  const found = Array.from(app.root.querySelectorAll('label')).find((l) => l.textContent?.includes(label));
  const control = found?.htmlFor ? app.root.querySelector<HTMLInputElement>(`#${found.htmlFor}`) : found?.querySelector('input');
  if (!control) {
    throw new Error(`No field labelled "${label}".`);
  }
  return control;
}

export async function type(app: AppHarness, label: string, value: string): Promise<void> {
  const input = field(app, label);
  input.value = value;
  input.dispatchEvent(new Event('input'));
  await settle(app);
}

export function button(app: AppHarness, name: string): HTMLButtonElement {
  const found = Array.from(app.root.querySelectorAll('button')).find((b) => b.textContent?.trim() === name);
  if (!found) {
    throw new Error(`No button "${name}".`);
  }
  return found;
}

export async function click(app: AppHarness, name: string): Promise<void> {
  button(app, name).click();
  await settle(app);
}

export const FUTURE = '2099-01-01T00:00:00+00:00';
export const PASSWORD = 'test-password-1';

/** Signs in through the login page as `me`, answering both requests. */
export async function signInAs(me: MeResponse, token = 'signed-in-token', expiresAt = FUTURE): Promise<AppHarness> {
  const app = await startApp('/login');
  await type(app, 'El. paštas', 'user@plates.example');
  await type(app, 'Slaptažodis', PASSWORD);
  await click(app, 'Prisijungti');
  await respond(app, app.http.expectOne('/api/auth/login'), { token, expiresAt });
  await respond(app, app.http.expectOne('/api/me'), me);
  return app;
}
