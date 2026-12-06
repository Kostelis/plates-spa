import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import {
  ProgramsClient,
  TargetResponse,
  WorkoutOutcomeResponse,
  WorkoutResponse,
  WorkoutsClient,
  WorkoutSetRequest,
} from '../api/plates-api';
import { ApiErrorItem, PageError, toPageError, UNREACHABLE } from '../api/api-errors';
import { decisionLabel } from '../shared/decision-labels';
import { localDateTimeWithOffset } from '../shared/local-time';
import { formatKg, formatRecord, formatWeight, parseWeight } from '../shared/weight';

/** One set row as typed: the raw text is kept, so what the client typed survives a rejection. */
interface SetRow {
  weight: string;
  reps: string;
}

interface ExerciseEntry {
  target: TargetResponse;
  rows: SetRow[];
  /** Left out of the request; the rows are kept as typed, so unticking brings them back. */
  skipped: boolean;
}

/**
 * An error in the place it is shown: under a set row (exercise and set), under an exercise (no set), or above the form
 * (no exercise).
 */
interface PlacedError {
  exerciseId: string | null;
  setNumber: number | null;
  message: string;
}

/** What one exercise of the request carried, so an error's exercise index and set number map back to the form. */
interface SentExercise {
  exerciseId: string;
  sets: number;
}

const ENTER_WEIGHT = 'Įveskite svorį skaičiumi';
const ENTER_REPS = 'Įveskite pakartojimų skaičių';
const LOG_ONE = 'Pažymėkite bent vieną pratimą';

/**
 * The client's workout page: today's Targets → a form prefilled with them (rows can be removed and added back up to the
 * planned count, an exercise skipped) → each logged exercise's decision, or every error at the set, exercise or form it
 * belongs to.
 */
@Component({
  selector: 'app-workout',
  templateUrl: './workout.html',
  styleUrl: './workout.css',
})
export class Workout {
  private readonly programs = inject(ProgramsClient);
  private readonly workouts = inject(WorkoutsClient);

  /** Null while loading; an empty list means no active program. */
  protected readonly targets = signal<TargetResponse[] | null>(null);
  protected readonly loadError = signal<string | null>(null);
  /** The form, reset from the Targets whenever they load; the rows are then edited in place. */
  protected readonly entries = linkedSignal(() => toEntries(this.targets() ?? []));
  /** The exercises not skipped: the only ones the client checks look at and the only ones sent. */
  protected readonly logged = computed(() => this.entries().filter((entry) => !entry.skipped));
  protected readonly saving = signal(false);
  protected readonly result = signal<WorkoutResponse | null>(null);
  /** The client checks' or the server's errors from the last submit; cleared by the next submit and by a reload. */
  protected readonly errors = signal<PlacedError[]>([]);
  protected readonly formErrors = computed(() => this.errors().filter((error) => error.exerciseId === null));

  /**
   * Made when the Targets load and kept until a save succeeds, so a retry after a lost response or a 409 reuses it and
   * the API returns the saved result instead of progressing twice.
   */
  private workoutId: string | null = null;

  protected readonly decisionLabel = decisionLabel;
  protected readonly formatWeight = formatWeight;
  protected readonly formatRecord = formatRecord;

  constructor() {
    this.load();
  }

  /** „3 × 5–8“ for double progression; other schemes' parameters are not interpreted, only the planned set count. */
  protected plan(target: TargetResponse): string {
    const p = target.parameters;
    return target.schemeKey === 'double-progression'
      ? `${p['sets']} × ${p['minReps']}–${p['maxReps']}`
      : `${target.sets} serijos`;
  }

  protected onWeightInput(exercise: number, set: number, event: Event): void {
    this.updateRow(exercise, set, { weight: (event.target as HTMLInputElement).value });
  }

  protected onRepsInput(exercise: number, set: number, event: Event): void {
    this.updateRow(exercise, set, { reps: (event.target as HTMLInputElement).value });
  }

  /** Removes the last row, down to one; the removed row's errors go with it. */
  protected removeRow(exercise: number): void {
    const entry = this.entries()[exercise];
    if (!this.canRemove(entry)) {
      return;
    }
    const removed = entry.rows.length;
    this.updateEntry(exercise, { rows: entry.rows.slice(0, -1) });
    this.dropErrors((error) => error.exerciseId === entry.target.exerciseId && error.setNumber === removed);
  }

  /** Adds a fresh row (the Target, empty reps), up to the planned count. */
  protected addRow(exercise: number): void {
    const entry = this.entries()[exercise];
    if (this.canAdd(entry)) {
      this.updateEntry(exercise, { rows: [...entry.rows, freshRow(entry.target)] });
    }
  }

  /** At least one row stays. */
  protected canRemove(entry: ExerciseEntry): boolean {
    return entry.rows.length > 1;
  }

  /** No more rows than the planned sets. */
  protected canAdd(entry: ExerciseEntry): boolean {
    return entry.rows.length < entry.target.sets;
  }

  /** Skipping drops the exercise's errors; the rows stay as typed for an undo. */
  protected onSkipChange(exercise: number, event: Event): void {
    const skipped = (event.target as HTMLInputElement).checked;
    const exerciseId = this.entries()[exercise].target.exerciseId;
    this.updateEntry(exercise, { skipped });
    if (skipped) {
      this.dropErrors((error) => error.exerciseId === exerciseId);
    }
  }

  protected exerciseErrors(exerciseId: string): PlacedError[] {
    return this.errors().filter((error) => error.exerciseId === exerciseId && error.setNumber === null);
  }

  protected setErrors(exerciseId: string, setNumber: number): PlacedError[] {
    return this.errors().filter((error) => error.exerciseId === exerciseId && error.setNumber === setNumber);
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.saving() || this.workoutId === null) {
      return;
    }

    // Clears the previous submit's errors; the client checks only catch what would send a half-filled set, the rest is
    // the server's.
    const problems = check(this.logged());
    this.errors.set(problems);
    if (problems.length > 0) {
      return;
    }

    const logged = this.logged();
    const sent: SentExercise[] = logged.map((entry) => ({ exerciseId: entry.target.exerciseId, sets: entry.rows.length }));
    this.saving.set(true);
    this.workouts
      .workouts({
        workoutId: this.workoutId,
        date: localDateTimeWithOffset(),
        exercises: logged.map((entry) => ({
          exerciseId: entry.target.exerciseId,
          sets: entry.rows.map(toSetRequest),
        })),
      })
      .subscribe({
        // 201 (saved now) and 200 (a replay of the same workout ID) are shown alike.
        next: (saved) => {
          this.workoutId = null;
          this.saving.set(false);
          this.result.set(saved);
        },
        // The form keeps its values and the workout ID is kept, so a retry returns a saved result, never progresses twice.
        error: (error: unknown) => {
          this.saving.set(false);
          this.errors.set(place(toPageError(error), sent));
        },
      });
  }

  /** A Record above the one shown before the workout (or the first one). */
  protected isNewRecord(outcome: WorkoutOutcomeResponse): boolean {
    if (outcome.record == null) {
      return false;
    }
    const before = this.targets()?.find((t) => t.exerciseId === outcome.exerciseId)?.record;
    return before == null || outcome.record > before;
  }

  protected newWorkout(): void {
    this.result.set(null);
    this.load();
  }

  private load(): void {
    this.targets.set(null);
    this.loadError.set(null);
    this.errors.set([]);
    this.programs.targets().subscribe({
      next: (targets) => {
        this.workoutId = targets.length > 0 ? crypto.randomUUID() : null;
        this.targets.set(targets);
      },
      error: (error: unknown) => this.loadError.set(toPageError(error).message ?? UNREACHABLE),
    });
  }

  private updateRow(exercise: number, set: number, change: Partial<SetRow>): void {
    const entry = this.entries()[exercise];
    this.updateEntry(exercise, { rows: entry.rows.map((row, j) => (j === set ? { ...row, ...change } : row)) });
  }

  private updateEntry(exercise: number, change: Partial<ExerciseEntry>): void {
    this.entries.update((entries) => entries.map((entry, i) => (i === exercise ? { ...entry, ...change } : entry)));
  }

  private dropErrors(matches: (error: PlacedError) => boolean): void {
    this.errors.update((errors) => errors.filter((error) => !matches(error)));
  }
}

/** One exercise per Target, one row per planned set: the weight prefilled with the Target, the reps empty. */
function toEntries(targets: TargetResponse[]): ExerciseEntry[] {
  return targets.map((target) => ({
    target,
    rows: Array.from({ length: target.sets }, () => freshRow(target)),
    skipped: false,
  }));
}

function freshRow(target: TargetResponse): SetRow {
  return { weight: formatKg(target.target), reps: '' };
}

/**
 * Typed reps as a whole number, null otherwise („8,5“, „abc“, empty). A minus sign and zero are kept: the 1–50 range is
 * the server's check.
 */
function parseReps(text: string): number | null {
  const trimmed = text.trim();
  return /^-?\d+$/.test(trimmed) ? Number(trimmed) : null;
}

/** The client checks on the logged exercises: at least one, and in every row a weight and reps that can be sent. */
function check(logged: ExerciseEntry[]): PlacedError[] {
  if (logged.length === 0) {
    return [{ exerciseId: null, setNumber: null, message: LOG_ONE }];
  }

  return logged.flatMap((entry) =>
    entry.rows.flatMap((row, i) => {
      const at = { exerciseId: entry.target.exerciseId, setNumber: i + 1 };
      return [
        ...(parseWeight(row.weight) === null ? [{ ...at, message: ENTER_WEIGHT }] : []),
        ...(parseReps(row.reps) === null ? [{ ...at, message: ENTER_REPS }] : []),
      ];
    }),
  );
}

/** A row as the API expects it; the client checks have passed, so both values parse. */
function toSetRequest(row: SetRow): WorkoutSetRequest {
  return { weight: parseWeight(row.weight)!, reps: parseReps(row.reps)! };
}

/** Places a failed save's errors; a single message (a detail, a 409, an unreachable server) goes above the form. */
function place(error: PageError, sent: SentExercise[]): PlacedError[] {
  if (error.errors === undefined) {
    return [{ exerciseId: null, setNumber: null, message: error.message ?? UNREACHABLE }];
  }
  return error.errors.map((item) => placeItem(item, sent));
}

/**
 * The exercise is the one at the item's index in the sent request (skipped exercises were left out), else the one with
 * its exercise ID. An exercise not on the form goes above the form, a set number with no row under its exercise, so no
 * error is lost. The API's text is kept as received.
 */
function placeItem(item: ApiErrorItem, sent: SentExercise[]): PlacedError {
  const exercise =
    item.exerciseIndex != null ? sent[item.exerciseIndex] : sent.find((s) => s.exerciseId === item.exerciseId);
  if (exercise === undefined) {
    return { exerciseId: null, setNumber: null, message: item.message };
  }
  const set = item.setNumber;
  const hasRow = set != null && Number.isInteger(set) && set >= 1 && set <= exercise.sets;
  return { exerciseId: exercise.exerciseId, setNumber: hasRow ? set : null, message: item.message };
}
