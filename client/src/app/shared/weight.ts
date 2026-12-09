import { formatNumber } from '@angular/common';
import { APP_LOCALE } from '../../locale';

/** A weight as „47,5 kg“, trailing zeros trimmed (as the backend's Weight prints it). */
export function formatWeight(kg: number): string {
  return `${formatKg(kg)} kg`;
}

/** A weight's number alone, as „47,5“: the workout form's prefilled value. */
export function formatKg(kg: number): string {
  return formatNumber(kg, APP_LOCALE, '1.0-1');
}

/** The message for a typed weight that `parseWeight` cannot read; the workout and program forms show it. */
export const ENTER_WEIGHT = 'Įveskite svorį skaičiumi';

/**
 * A typed weight as a number: a comma or a dot as the decimal separator („47,5“ and „47.5“ → 47.5), null when it is not a
 * number. A minus sign is kept, since a negative weight is the server's check. JavaScript numbers are safe here: the
 * value is only sent, never computed with.
 */
export function parseWeight(text: string): number | null {
  const trimmed = text.trim();
  return /^-?\d+([.,]\d+)?$/.test(trimmed) ? Number(trimmed.replace(',', '.')) : null;
}

/** A Record (1RM, to 0,1 kg) as „76,0 kg“, always with one decimal. */
export function formatRecord(kg: number): string {
  return `${formatNumber(kg, APP_LOCALE, '1.1-1')} kg`;
}
