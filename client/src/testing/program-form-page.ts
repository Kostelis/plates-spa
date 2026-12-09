// Helpers for the program form (`/programs/new`, `/programs/:programId`), on top of the one seam (app-harness.ts).
import { AppHarness, settle } from './app-harness';

const squash = (text: string | null | undefined): string => (text ?? '').replace(/\s+/g, ' ').trim();

/** The labels of an exercise row's controls, in the order shown. */
export const rowLabels = {
  exercise: 'Pratimas',
  sets: 'Serijos',
  minReps: 'Min. pakartojimų',
  maxReps: 'Maks. pakartojimų',
  startingWeight: 'Pradinis svoris, kg',
  increment: 'Prieaugis, kg',
  deload: 'Mažinimo dydis, %',
  failureLimit: 'Nesėkmių riba',
} as const;

/** What one exercise row holds, as typed; the select holds the Catalogue exercise's ID. */
export type RowValues = Partial<Record<keyof typeof rowLabels, string>>;

/** The exercise rows, in the order shown. */
export function rows(app: AppHarness): HTMLFieldSetElement[] {
  return Array.from(app.root.querySelectorAll<HTMLFieldSetElement>('fieldset.program-exercise'));
}

function row(app: AppHarness, index: number): HTMLFieldSetElement {
  const found = rows(app)[index];
  if (!found) {
    throw new Error(`No exercise row ${index}.`);
  }
  return found;
}

/** The control labelled `label` in row `index`. */
export function rowControl(app: AppHarness, index: number, label: string): HTMLInputElement | HTMLSelectElement {
  const fieldset = row(app, index);
  const found = Array.from(fieldset.querySelectorAll('label')).find((l) => squash(l.textContent) === label);
  const control = found?.htmlFor ? fieldset.querySelector<HTMLInputElement | HTMLSelectElement>(`#${found.htmlFor}`) : null;
  if (!control) {
    throw new Error(`No field "${label}" in row ${index}.`);
  }
  return control;
}

/** Every control of row `index` as shown. */
export function rowValues(app: AppHarness, index: number): Required<RowValues> {
  const entries = Object.entries(rowLabels).map(([key, label]) => [key, rowControl(app, index, label).value]);
  return Object.fromEntries(entries) as Required<RowValues>;
}

export async function fillRow(app: AppHarness, index: number, values: RowValues): Promise<void> {
  for (const [key, value] of Object.entries(values) as [keyof typeof rowLabels, string][]) {
    const control = rowControl(app, index, rowLabels[key]);
    control.value = value;
    control.dispatchEvent(new Event(control instanceof HTMLSelectElement ? 'change' : 'input'));
    await settle(app);
  }
}

/** The errors shown inside row `index`. */
export function rowErrors(app: AppHarness, index: number): string[] {
  return Array.from(row(app, index).querySelectorAll('.field-error, .row-errors li')).map((e) => squash(e.textContent));
}

/** The errors shown above the form. */
export function formErrors(app: AppHarness): string[] {
  return Array.from(app.root.querySelectorAll('.form-errors li')).map((e) => squash(e.textContent));
}

/** The program name as shown in the form. */
export function programName(app: AppHarness): string {
  return (app.root.querySelector<HTMLInputElement>('#program-name'))?.value ?? '';
}
