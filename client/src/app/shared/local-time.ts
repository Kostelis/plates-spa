/**
 * The browser's local time with its UTC offset, e.g. „2026-12-06T18:30:00+02:00“: the API stores a workout's calendar
 * date in the client's own offset, so the offset is sent rather than UTC.
 */
export function localDateTimeWithOffset(now: Date = new Date()): string {
  const offsetMinutes = -now.getTimezoneOffset();
  const sign = offsetMinutes >= 0 ? '+' : '-';
  const offset = Math.abs(offsetMinutes);
  const date = `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
  const time = `${pad(now.getHours())}:${pad(now.getMinutes())}:${pad(now.getSeconds())}`;
  return `${date}T${time}${sign}${pad(Math.floor(offset / 60))}:${pad(offset % 60)}`;
}

function pad(value: number): string {
  return String(value).padStart(2, '0');
}
