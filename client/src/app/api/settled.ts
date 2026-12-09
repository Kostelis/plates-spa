import { catchError, map, Observable, of } from 'rxjs';
import { toPageError, UNREACHABLE } from './api-errors';

/** One request's outcome: its value, or the message the page shows for its error. */
export type Loaded<T> = { ok: true; value: T } | { ok: false; message: string };

/** A request that never fails: in a `forkJoin`, one failing request does not cancel the others. */
export function settled<T>(request: Observable<T>): Observable<Loaded<T>> {
  return request.pipe(
    map((value): Loaded<T> => ({ ok: true, value })),
    catchError((error: unknown) => of<Loaded<T>>({ ok: false, message: toPageError(error).message ?? UNREACHABLE })),
  );
}
