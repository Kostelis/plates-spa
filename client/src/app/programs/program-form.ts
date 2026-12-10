import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import {
  CatalogueClient,
  CatalogueExerciseResponse,
  CreateProgramRequest,
  ProgramExerciseRequest,
  ProgramExerciseResponse,
  ProgramsClient,
} from '../api/plates-api';
import { messageOf, PageError, toPageError } from '../api/api-errors';
import { settled } from '../api/settled';
import { ENTER_WEIGHT, formatKg, parseWeight } from '../shared/weight';

/** The only scheme on `main`. */
const SCHEME_KEY = 'double-progression';

/** Mirrors ProgramEndpoints.NameRequired (src/Plates.Api/Programs/ProgramEndpoints.cs). */
const NAME_REQUIRED = 'Programos pavadinimas negali būti tuščias';
const CHOOSE_EXERCISE = 'Pasirinkite pratimą';
const ENTER_WHOLE_NUMBER = 'Įveskite sveikąjį skaičių';
const ENTER_PERCENT = 'Įveskite procentus skaičiumi';

/**
 * A new row's prefill, as typed: the scheme's defaults DefaultDeloadPercentage (0.10, shown as a percent) and
 * DefaultFailureLimit in src/Plates.Engine/DoubleProgressionParameters.cs.
 */
const DEFAULT_DELOAD_PERCENT = '10';
const DEFAULT_FAILURE_LIMIT = '2';

/** One exercise row as typed; `key` follows the row when it moves, so its errors move with it. */
interface ExerciseRow {
  key: number;
  exerciseId: string;
  sets: string;
  minReps: string;
  maxReps: string;
  startingWeight: string;
  increment: string;
  deload: string;
  failureLimit: string;
}

type RowField = Exclude<keyof ExerciseRow, 'key'>;
type NumberField = Exclude<RowField, 'exerciseId'>;

/** How a number field is read: a whole number, a weight (comma or dot) or a percentage sent as a fraction. */
type Kind = 'whole' | 'weight' | 'percent';

interface NumberFieldSpec {
  field: NumberField;
  label: string;
  kind: Kind;
}

interface FieldGroup {
  heading: string;
  fields: readonly NumberFieldSpec[];
}

/** The row's number fields in the order shown, in two groups under their headings. */
const fieldGroups: readonly FieldGroup[] = [
  {
    heading: 'Serijos ir pakartojimai',
    fields: [
      { field: 'sets', label: 'Serijos', kind: 'whole' },
      { field: 'minReps', label: 'Min. pakartojimų', kind: 'whole' },
      { field: 'maxReps', label: 'Maks. pakartojimų', kind: 'whole' },
    ],
  },
  {
    heading: 'Svoris ir progresija',
    fields: [
      { field: 'startingWeight', label: 'Pradinis svoris, kg', kind: 'weight' },
      { field: 'increment', label: 'Prieaugis, kg', kind: 'weight' },
      { field: 'deload', label: 'Mažinimo dydis, %', kind: 'percent' },
      { field: 'failureLimit', label: 'Nesėkmių riba', kind: 'whole' },
    ],
  },
];

const numberFields: readonly NumberFieldSpec[] = fieldGroups.flatMap((group) => group.fields);

const parsers: Record<Kind, (text: string) => number | null> = {
  whole: parseWholeNumber,
  weight: parseWeight,
  percent: percentToFraction,
};

const kindMessages: Record<Kind, string> = {
  whole: ENTER_WHOLE_NUMBER,
  weight: ENTER_WEIGHT,
  percent: ENTER_PERCENT,
};

/**
 * A program exercise's `parameters` for the double progression scheme, as sent and as returned. Mirrors
 * src/Plates.Engine/DoubleProgressionParameters.cs.
 */
interface DoubleProgressionParameters {
  sets: number;
  minReps: number;
  maxReps: number;
  startingWeight: number;
  increment: number;
  deloadPercentage: number;
  failureLimit: number;
}

/**
 * Creating a program (`/programs/new`) or editing one (`/programs/:programId`): a name and exercise rows from the
 * Catalogue (GET /exercises) with the double progression parameters, sent with POST /programs or PUT /programs/{id}.
 * The edit page takes the program from GET /programs. The client catches only empty and non-numeric fields; every other
 * rule is the server's, and its errors show under the row of their `exerciseIndex`, or above the form.
 */
@Component({
  selector: 'app-program-form',
  imports: [RouterLink],
  templateUrl: './program-form.html',
  styleUrl: './program-form.css',
})
export class ProgramForm {
  private readonly catalogueApi = inject(CatalogueClient);
  private readonly programsApi = inject(ProgramsClient);
  private readonly router = inject(Router);

  /** The program being edited; null on `/programs/new`. */
  protected readonly programId = inject(ActivatedRoute).snapshot.paramMap.get('programId');

  /** Null while loading; the form shows only once it is here. */
  protected readonly catalogue = signal<CatalogueExerciseResponse[] | null>(null);
  protected readonly loadError = signal<string | null>(null);
  /** The edited program is not in the coach's list. */
  protected readonly notFound = signal(false);

  protected readonly name = signal('');
  protected readonly rows = signal<ExerciseRow[]>([]);
  private nextKey = 0;

  /** The client checks' messages: `name`, or `{rowKey}.{field}`. */
  protected readonly fieldErrors = signal<Record<string, string>>({});
  /** The server's errors of a row, by the row's key. */
  protected readonly rowErrors = signal<Partial<Record<number, string[]>>>({});
  /** Errors of no row: the server's program-level errors, an unreachable server. */
  protected readonly formErrors = signal<string[]>([]);
  protected readonly saving = signal(false);

  protected readonly fieldGroups = fieldGroups;

  constructor() {
    const programId = this.programId;
    if (programId === null) {
      this.rows.set([this.newRow()]);
      this.catalogueApi.exercises().subscribe({
        next: (exercises) => this.catalogue.set(exercises),
        error: (error: unknown) => this.loadError.set(messageOf(toPageError(error))),
      });
      return;
    }

    // Both requests run at once; the page decides once both have answered, and the programs' error wins.
    forkJoin([settled(this.programsApi.programsAll()), settled(this.catalogueApi.exercises())]).subscribe(([programs, exercises]) => {
      if (!programs.ok) {
        this.loadError.set(programs.message);
        return;
      }
      if (!exercises.ok) {
        this.loadError.set(exercises.message);
        return;
      }
      const program = programs.value.find((p) => p.id === programId);
      if (!program) {
        this.notFound.set(true);
        return;
      }
      this.name.set(program.name);
      this.rows.set(program.exercises.map((exercise) => this.storedRow(exercise)));
      this.catalogue.set(exercises.value);
    });
  }

  protected onNameInput(event: Event): void {
    this.name.set((event.target as HTMLInputElement).value);
  }

  protected onFieldInput(key: number, field: RowField, event: Event): void {
    const value = (event.target as HTMLInputElement | HTMLSelectElement).value;
    this.rows.update((rows) => rows.map((row) => (row.key === key ? { ...row, [field]: value } : row)));
  }

  protected addRow(): void {
    this.rows.update((rows) => [...rows, this.newRow()]);
  }

  protected removeRow(key: number): void {
    this.rows.update((rows) => rows.filter((row) => row.key !== key));
  }

  /** Swaps the row at `index` with its neighbour above (-1) or below (+1). */
  protected moveRow(index: number, by: -1 | 1): void {
    this.rows.update((rows) => {
      const moved = [...rows];
      [moved[index], moved[index + by]] = [moved[index + by], moved[index]];
      return moved;
    });
  }

  protected fieldError(key: string): string | undefined {
    return this.fieldErrors()[key];
  }

  protected save(event: Event): void {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    const rows = this.rows();
    const errors = check(this.name(), rows);
    this.fieldErrors.set(errors);
    this.rowErrors.set({});
    this.formErrors.set([]);
    if (Object.keys(errors).length > 0) {
      return;
    }

    const body: CreateProgramRequest = { name: this.name(), exercises: rows.map(toExerciseRequest) };
    const request = this.programId === null ? this.programsApi.programsPOST(body) : this.programsApi.programsPUT(this.programId, body);
    this.saving.set(true);
    request.subscribe({
      next: () => void this.router.navigateByUrl('/programs'),
      error: (error: unknown) => {
        this.saving.set(false);
        const { byRow, above } = place(toPageError(error), rows);
        this.rowErrors.set(byRow);
        this.formErrors.set(above);
      },
    });
  }

  /** A new row: empty, but for the scheme's defaults. */
  private newRow(): ExerciseRow {
    return {
      key: this.nextKey++,
      exerciseId: '',
      sets: '',
      minReps: '',
      maxReps: '',
      startingWeight: '',
      increment: '',
      deload: DEFAULT_DELOAD_PERCENT,
      failureLimit: DEFAULT_FAILURE_LIMIT,
    };
  }

  /** A stored exercise as the form shows it: weights with a comma, the Deload percentage as a percent. */
  private storedRow(exercise: ProgramExerciseResponse): ExerciseRow {
    const parameters = exercise.parameters as DoubleProgressionParameters;
    return {
      key: this.nextKey++,
      exerciseId: exercise.exerciseId,
      sets: String(parameters.sets),
      minReps: String(parameters.minReps),
      maxReps: String(parameters.maxReps),
      startingWeight: formatKg(parameters.startingWeight),
      increment: formatKg(parameters.increment),
      deload: fractionToPercent(parameters.deloadPercentage),
      failureLimit: String(parameters.failureLimit),
    };
  }
}

/** The client checks: a name, a chosen exercise and every number field a number of its kind. Keys as in `fieldErrors`. */
function check(name: string, rows: ExerciseRow[]): Record<string, string> {
  const errors: Record<string, string> = {};
  if (name === '') {
    errors['name'] = NAME_REQUIRED;
  }
  for (const row of rows) {
    if (row.exerciseId === '') {
      errors[`${row.key}.exerciseId`] = CHOOSE_EXERCISE;
    }
    for (const spec of numberFields) {
      if (parsers[spec.kind](row[spec.field]) === null) {
        errors[`${row.key}.${spec.field}`] = kindMessages[spec.kind];
      }
    }
  }
  return errors;
}

/** A server error's place: under the row sent at its `exerciseIndex` (by the row's key), else above the form. */
function place(error: PageError, sent: ExerciseRow[]): { byRow: Partial<Record<number, string[]>>; above: string[] } {
  if (error.errors === undefined) {
    return { byRow: {}, above: [messageOf(error)] };
  }

  const byRow: Partial<Record<number, string[]>> = {};
  const above: string[] = [];
  for (const item of error.errors) {
    const row = item.exerciseIndex == null ? undefined : sent[item.exerciseIndex];
    if (row) {
      (byRow[row.key] ??= []).push(item.message);
    } else {
      above.push(item.message);
    }
  }
  return { byRow, above };
}

/** A row as the API expects it. */
function toExerciseRequest(row: ExerciseRow): ProgramExerciseRequest {
  // The client checks have passed, so every field parses.
  const parameters: DoubleProgressionParameters = {
    sets: parseWholeNumber(row.sets)!,
    minReps: parseWholeNumber(row.minReps)!,
    maxReps: parseWholeNumber(row.maxReps)!,
    startingWeight: parseWeight(row.startingWeight)!,
    increment: parseWeight(row.increment)!,
    deloadPercentage: percentToFraction(row.deload)!,
    failureLimit: parseWholeNumber(row.failureLimit)!,
  };
  return { exerciseId: row.exerciseId, schemeKey: SCHEME_KEY, parameters };
}

/** Typed text as a whole number, null otherwise („3,5“, „abc“, empty). A minus sign and zero are the server's check. */
function parseWholeNumber(text: string): number | null {
  const trimmed = text.trim();
  return /^-?\d+$/.test(trimmed) ? Number(trimmed) : null;
}

/**
 * A typed percentage as a fraction by moving the decimal point in the text, never by dividing: „10“ → 0.1,
 * „7,5“ → 0.075, „2,3“ → 0.023 (2.3 / 100 in floating point is 0.022999…). A comma or a dot; null when not a number.
 */
function percentToFraction(text: string): number | null {
  const match = /^(-?)(\d+)(?:[.,](\d+))?$/.exec(text.trim());
  if (!match) {
    return null;
  }
  const [, sign, whole, fraction = ''] = match;
  const digits = whole.padStart(3, '0');
  return Number(`${sign}${digits.slice(0, -2)}.${digits.slice(-2)}${fraction}`);
}

/**
 * A stored fraction as the percentage typed, by moving the decimal point in the text, never by multiplying: 0.1 → „10“,
 * 0.075 → „7,5“, 0.07 → „7“ (0.07 * 100 in floating point is 7.000000000000001). The inverse of `percentToFraction`.
 */
function fractionToPercent(fraction: number): string {
  const [whole, decimals = ''] = String(fraction).split('.');
  const padded = decimals.padEnd(2, '0');
  const percentWhole = (whole + padded.slice(0, 2)).replace(/^(-?)0+(?=\d)/, '$1');
  const percentDecimals = padded.slice(2);
  return percentDecimals === '' ? percentWhole : `${percentWhole},${percentDecimals}`;
}
