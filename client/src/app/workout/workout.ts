import { Component, inject, linkedSignal, signal } from '@angular/core';
import {
  ProgramsClient,
  TargetResponse,
  WorkoutOutcomeResponse,
  WorkoutResponse,
  WorkoutsClient,
  WorkoutSetRequest,
} from '../api/plates-api';
import { toPageError, UNREACHABLE } from '../api/api-errors';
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
}

/**
 * The client's workout page: today's Targets → a form prefilled with them → each exercise's decision. Errors, fewer sets
 * and skipped exercises come in slice 03.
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
  protected readonly saving = signal(false);
  protected readonly result = signal<WorkoutResponse | null>(null);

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

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.saving() || this.workoutId === null) {
      return;
    }

    this.saving.set(true);
    this.workouts
      .workouts({
        workoutId: this.workoutId,
        date: localDateTimeWithOffset(),
        exercises: this.entries().map((entry) => ({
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
        // Slice 03 shows the errors; the workout ID is kept for the retry.
        error: () => this.saving.set(false),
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
    this.programs.targets().subscribe({
      next: (targets) => {
        this.workoutId = targets.length > 0 ? crypto.randomUUID() : null;
        this.targets.set(targets);
      },
      error: (error: unknown) => this.loadError.set(toPageError(error).message ?? UNREACHABLE),
    });
  }

  private updateRow(exercise: number, set: number, change: Partial<SetRow>): void {
    this.entries.update((entries) =>
      entries.map((entry, i) =>
        i !== exercise
          ? entry
          : { ...entry, rows: entry.rows.map((row, j) => (j === set ? { ...row, ...change } : row)) },
      ),
    );
  }
}

/** One exercise per Target, one row per planned set: the weight prefilled with the Target, the reps empty. */
function toEntries(targets: TargetResponse[]): ExerciseEntry[] {
  return targets.map((target) => ({
    target,
    rows: Array.from({ length: target.sets }, () => ({ weight: formatKg(target.target), reps: '' })),
  }));
}

/**
 * A row as the API expects it. 02-only stopgap: a value that is not a number is sent as null and the server rejects the
 * workout; slice 03 replaces this with the client checks („Įveskite svorį skaičiumi“, „Įveskite pakartojimų skaičių“).
 */
function toSetRequest(row: SetRow): WorkoutSetRequest {
  const reps = row.reps.trim();
  return {
    weight: parseWeight(row.weight) as number | undefined,
    reps: (/^\d+$/.test(reps) ? Number(reps) : null) as number | undefined,
  };
}
