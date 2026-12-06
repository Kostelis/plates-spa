import { formatNumber } from '@angular/common';
import { APP_LOCALE } from '../../locale';

/** A weight as „47,5 kg“, trailing zeros trimmed (as the backend's Weight prints it). */
export function formatWeight(kg: number): string {
  return `${formatNumber(kg, APP_LOCALE, '1.0-1')} kg`;
}

/** A Record (1RM, to 0,1 kg) as „76,0 kg“, always with one decimal. */
export function formatRecord(kg: number): string {
  return `${formatNumber(kg, APP_LOCALE, '1.1-1')} kg`;
}
