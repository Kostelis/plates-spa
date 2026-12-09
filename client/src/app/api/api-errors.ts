import { ApiException, ErrorItem } from './plates-api';

/** What a page shows for a failed request: the 400's errors (a list, or keyed by field), or one message. */
export interface PageError {
  errors?: ErrorItem[];
  /** ASP.NET's validation problem (`HttpValidationProblemDetails`): messages keyed by the field name the API uses. */
  fieldErrors?: Record<string, string[]>;
  message?: string;
}

export const UNREACHABLE = 'Nepavyko susisiekti su serveriu. Bandykite dar kartą.';

const statusesWithDetail = [400, 401, 404, 409, 410];

/** Turns what the generated client throws into what pages show; texts from the API are passed on unchanged. */
export function toPageError(error: unknown): PageError {
  if (!(error instanceof ApiException) || !statusesWithDetail.includes(error.status)) {
    return { message: UNREACHABLE };
  }

  const problem = parseProblem(error.response);
  const detail = detailOf(problem);
  if (error.status === 400 && Array.isArray(problem?.errors) && problem.errors.length > 0) {
    return { errors: problem.errors as ErrorItem[] };
  }
  if (error.status === 400 && isFieldErrors(problem?.errors)) {
    // The detail too, when sent: pages that show only a message keep showing it.
    return detail
      ? { fieldErrors: problem.errors, message: detail }
      : { fieldErrors: problem.errors };
  }
  if (detail) {
    return { message: detail };
  }
  return { message: UNREACHABLE };
}

/** One line for a failed request: the detail, else the first field message (a 400 without detail), else unreachable. */
export function messageOf(pageError: PageError): string {
  return pageError.message ?? Object.values(pageError.fieldErrors ?? {}).flat()[0] ?? UNREACHABLE;
}

/** A non-empty `{ field: [messages] }` object. */
function isFieldErrors(errors: unknown): errors is Record<string, string[]> {
  if (typeof errors !== 'object' || errors === null || Array.isArray(errors)) {
    return false;
  }
  const entries = Object.values(errors);
  return (
    entries.length > 0 &&
    entries.every(
      (messages) => Array.isArray(messages) && messages.every((m) => typeof m === 'string'),
    )
  );
}

/** The problem's detail when it is a non-empty string. */
function detailOf(problem: { detail?: unknown } | null): string | undefined {
  return typeof problem?.detail === 'string' && problem.detail !== '' ? problem.detail : undefined;
}

function parseProblem(text: string): { errors?: unknown; detail?: unknown } | null {
  try {
    const parsed: unknown = JSON.parse(text);
    return typeof parsed === 'object' && parsed !== null ? parsed : null;
  } catch {
    return null;
  }
}
