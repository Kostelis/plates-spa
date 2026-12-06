import { DecisionCode, TargetResponse } from '../api/plates-api';
import { TestRequest } from '@angular/common/http/testing';
import { AppHarness, button, click, failNetwork, respond, sentBody, signInAs, visibleText } from '../../testing/app-harness';
import { clientMe } from '../../testing/fixtures';
import {
  BENCH_PRESS_ID,
  benchPressTarget,
  REASONS,
  section7Result,
  SQUAT_ID,
  squatOutcome,
  squatTarget,
} from '../../testing/workout-fixtures';
import {
  blockText,
  logReps,
  logSection7Workout,
  openWorkoutPage,
  repsField,
  respondCreated,
  restoreTimeZone,
  typeWeight,
  useTimeZone,
  UUID,
  weightField,
} from '../../testing/workout-page';

const SAVE = 'Išsaugoti treniruotę';

describe('Workout page', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
    restoreTimeZone();
    sessionStorage.clear();
  });

  describe("today's Targets", () => {
    it('sends GET /api/me/targets and shows every exercise in program order with its plan, Target and Record', async () => {
      const app = await openWorkoutPage();

      expect(blockText(app, 'Pritūpimas')).toContain('3 × 5–8');
      expect(blockText(app, 'Pritūpimas')).toContain('Tikslas: 60 kg');
      expect(blockText(app, 'Pritūpimas')).toContain('Rekordas: 74,0 kg');
      expect(blockText(app, 'Spaudimas gulint')).toContain('3 × 6–10');
      expect(blockText(app, 'Spaudimas gulint')).toContain('Tikslas: 47,5 kg');
      expect(blockText(app, 'Spaudimas gulint')).toContain('Rekordas: 58,6 kg');
      const names = Array.from(app.root.querySelectorAll('article h2')).map((h) => h.textContent?.trim());
      expect(names).toEqual(['Pritūpimas', 'Spaudimas gulint']);
    });

    it('shows „Kraunama…“ and no form until GET /api/me/targets is answered', async () => {
      const app = await signInAs(clientMe);

      app.http.expectOne('/api/me/targets');
      expect(visibleText(app)).toContain('Kraunama…');
      expect(app.root.querySelectorAll('input')).toHaveLength(0);
      expect(() => button(app, SAVE)).toThrow();
    });

    it('sends the request with GET and the token', async () => {
      const app = await signInAs(clientMe, 'client-token');

      const targets = app.http.expectOne('/api/me/targets');
      expect(targets.request.method).toBe('GET');
      expect(targets.request.headers.get('Authorization')).toBe('Bearer client-token');
    });

    it('shows „Rekordo dar nėra“ for an exercise without a Record', async () => {
      const app = await openWorkoutPage([squatTarget, { ...benchPressTarget, record: null } as unknown as TargetResponse]);

      expect(blockText(app, 'Spaudimas gulint')).toContain('Rekordo dar nėra');
      expect(blockText(app, 'Spaudimas gulint')).not.toContain('Rekordas:');
    });

    it('shows „{sets} serijos“ and the planned number of rows for a scheme other than double-progression', async () => {
      const topSet: TargetResponse = {
        ...squatTarget,
        schemeKey: 'top-set-back-off',
        sets: 3,
        parameters: { startingWeight: 60, increment: 5 },
      };
      const app = await openWorkoutPage([topSet]);

      expect(blockText(app, 'Pritūpimas')).toContain('3 serijos');
      expect(blockText(app, 'Pritūpimas')).not.toContain('×');
      expect(weightField(app, 'Pritūpimas', 3)).toBeTruthy();
      expect(() => weightField(app, 'Pritūpimas', 4)).toThrow();
    });

    it('has one row per planned set, the weight prefilled with the Target (with a comma) and the reps empty', async () => {
      const app = await openWorkoutPage();

      for (const set of [1, 2, 3]) {
        expect(weightField(app, 'Pritūpimas', set).value).toBe('60');
        expect(repsField(app, 'Pritūpimas', set).value).toBe('');
        expect(weightField(app, 'Spaudimas gulint', set).value).toBe('47,5');
        expect(repsField(app, 'Spaudimas gulint', set).value).toBe('');
      }
      expect(() => weightField(app, 'Pritūpimas', 4)).toThrow();
      expect(() => weightField(app, 'Spaudimas gulint', 4)).toThrow();
    });

    it('shows „Jums nepriskirta programa“ and no form when the Targets list is empty', async () => {
      const app = await openWorkoutPage([]);

      expect(visibleText(app)).toContain('Jums nepriskirta programa');
      expect(app.root.querySelectorAll('input')).toHaveLength(0);
      expect(() => button(app, SAVE)).toThrow();
    });

    it.each([
      ['a network error', 0],
      ['a 500', 500],
    ])('shows „Nepavyko susisiekti su serveriu…“ and no form when loading the Targets ends in %s', async (_, status) => {
      const app = await signInAs(clientMe);

      const targets = app.http.expectOne('/api/me/targets');
      if (status === 0) {
        await failNetwork(app, targets);
      } else {
        await respond(app, targets, { status, title: 'Internal Server Error' }, status);
      }

      expect(visibleText(app)).toContain('Nepavyko susisiekti su serveriu. Bandykite dar kartą.');
      expect(app.root.querySelectorAll('input')).toHaveLength(0);
      expect(() => button(app, SAVE)).toThrow();
    });
  });

  describe('submitting', () => {
    it('sends one POST /api/workouts with a UUID, the local date with its UTC offset and the sets in order as numbers', async () => {
      useTimeZone('Europe/Vilnius');
      const app = await openWorkoutPage();
      vi.useFakeTimers({ toFake: ['Date'] });
      vi.setSystemTime(new Date('2026-12-06T16:30:00Z'));
      await logSection7Workout(app);

      await click(app, SAVE);

      const request = app.http.expectOne('/api/workouts');
      expect(request.request.method).toBe('POST');
      expect(request.request.headers.get('Authorization')).toBe('Bearer signed-in-token');
      const body = sentBody(request) as { workoutId: string };
      expect(body.workoutId).toMatch(UUID);
      expect(body).toEqual({
        workoutId: body.workoutId,
        date: '2026-12-06T18:30:00+02:00',
        exercises: [
          {
            exerciseId: SQUAT_ID,
            sets: [
              { weight: 60, reps: 8 },
              { weight: 60, reps: 8 },
              { weight: 60, reps: 8 },
            ],
          },
          {
            exerciseId: BENCH_PRESS_ID,
            sets: [
              { weight: 47.5, reps: 7 },
              { weight: 47.5, reps: 5 },
              { weight: 47.5, reps: 4 },
            ],
          },
        ],
      });
    });

    it.each(['47,5', '47.5'])('sends a weight typed as „%s“ as 47.5', async (typed) => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);
      await typeWeight(app, 'Pritūpimas', 3, typed);

      await click(app, SAVE);

      const body = sentBody(app.http.expectOne('/api/workouts')) as {
        exercises: { sets: { weight: unknown }[] }[];
      };
      expect(body.exercises[0].sets[2].weight).toBe(47.5);
    });

    it('disables the button while the request runs, so a double click sends one request', async () => {
      const app = await openWorkoutPage();
      await logSection7Workout(app);

      await click(app, SAVE);
      expect(button(app, SAVE).disabled).toBe(true);
      await click(app, SAVE);

      app.http.expectOne('/api/workouts');
      app.http.verify();
    });
  });

  describe('the result', () => {
    async function submitSection7(): Promise<{ app: AppHarness; request: TestRequest; workoutId: string }> {
      const app = await openWorkoutPage();
      await logSection7Workout(app);
      await click(app, SAVE);
      const request = app.http.expectOne('/api/workouts');
      return { app, request, workoutId: (sentBody(request) as { workoutId: string }).workoutId };
    }

    function expectSection7Result(app: AppHarness): void {
      const squat = blockText(app, 'Pritūpimas');
      expect(squat).toContain('Kitas tikslas: 65 kg');
      expect(squat).toContain('DIDINTI');
      expect(squat).toContain(REASONS[DecisionCode.Increase]);
      expect(squat).toContain('Nesėkmių iš eilės: 0');
      expect(squat).toContain('Rekordas: 76,0 kg');
      expect(squat).toContain('Naujas rekordas!');

      const bench = blockText(app, 'Spaudimas gulint');
      expect(bench).toContain('Kitas tikslas: 42,5 kg');
      expect(bench).toContain('MAŽINTI');
      expect(bench).toContain(REASONS[DecisionCode.Deload]);
      expect(bench).toContain('Nesėkmių iš eilės: 0');
      expect(bench).toContain('Rekordas: 58,6 kg');
      expect(bench).not.toContain('Naujas rekordas!');

      expect(visibleText(app)).toContain('Treniruotė išsaugota');
      expect(app.root.querySelectorAll('input')).toHaveLength(0);
    }

    it('shows a 201 per exercise: new Target, decision, reason, Failure counter and Record, a new Record marked', async () => {
      const { app, request, workoutId } = await submitSection7();

      await respondCreated(app, request, section7Result(workoutId));

      expectSection7Result(app);
    });

    it('shows a 200 (a replay) exactly like a 201', async () => {
      const { app, request, workoutId } = await submitSection7();

      await respond(app, request, section7Result(workoutId));

      expectSection7Result(app);
    });

    it.each([
      [DecisionCode.Increase, 'DIDINTI'],
      [DecisionCode.Limit, 'RIBA'],
      [DecisionCode.Hold, 'IŠLAIKYTI'],
      [DecisionCode.Failure, 'NESĖKMĖ'],
      [DecisionCode.Deload, 'MAŽINTI'],
    ])('shows %s as „%s“ with the reason text the API sent', async (code, label) => {
      const { app, request, workoutId } = await submitSection7();
      const reasonFromApi = `Priežastis iš API: ${code}`;

      await respondCreated(app, request, {
        workoutId,
        date: '2026-12-06',
        exercises: [{ ...squatOutcome, code, reason: reasonFromApi }],
      });

      const squat = blockText(app, 'Pritūpimas');
      expect(squat).toContain(label);
      expect(squat).toContain(reasonFromApi);
      expect(squat).not.toContain(REASONS[code]);
    });

    it('„Nauja treniruotė“ loads the Targets again, and the next submit carries a new workout ID', async () => {
      const ids = ['3f0c8a52-6d1e-4c43-9d0e-6a3c2a9e0b01', '3f0c8a52-6d1e-4c43-9d0e-6a3c2a9e0b02'] as const;
      vi.spyOn(crypto, 'randomUUID').mockReturnValueOnce(ids[0]).mockReturnValueOnce(ids[1]);
      const { app, request, workoutId } = await submitSection7();
      expect(workoutId).toBe(ids[0]);
      await respondCreated(app, request, section7Result(workoutId));

      await click(app, 'Nauja treniruotė');
      await respond(app, app.http.expectOne('/api/me/targets'), [
        { ...squatTarget, target: 65, record: 76 },
        { ...benchPressTarget, target: 42.5 },
      ]);

      expect(blockText(app, 'Pritūpimas')).toContain('Tikslas: 65 kg');
      expect(blockText(app, 'Spaudimas gulint')).toContain('Tikslas: 42,5 kg');
      expect(weightField(app, 'Spaudimas gulint', 1).value).toBe('42,5');
      await logReps(app, 'Pritūpimas', [5, 5, 5]);
      await logReps(app, 'Spaudimas gulint', [8, 8, 8]);
      await click(app, SAVE);

      expect((sentBody(app.http.expectOne('/api/workouts')) as { workoutId: string }).workoutId).toBe(ids[1]);
    });
  });
});
