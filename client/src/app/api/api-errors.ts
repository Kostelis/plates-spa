import { ApiException, ErrorItem } from './plates-api';

/** What a page shows for a failed request: the 400's errors (a list, or keyed by field), or one message. */
export interface PageError {
  errors?: ErrorItem[];
  /** ASP.NET's validation problem (`HttpValidationProblemDetails`): messages keyed by the field name the API uses. */
  fieldErrors?: Record<string, string[]>;
  message?: string;
}

export const UNREACHABLE = 'Nepavyko susisiekti su serveriu. Bandykite dar kartą.';

const statusesWithDetail = [400, 401, 404, 409];

/** Turns what the generated client throws into what pages show; texts from the API are passed on unchanged. */
export function toPageError(error: unknown): PageError {
  if (!(error instanceof ApiException) || !statusesWithDetail.includes(error.status)) {
    return { message: UNREACHABLE };
  }

  const problem = parseProblem(error.response);
  if (error.status === 400 && Array.isArray(problem?.errors) && problem.errors.length > 0) {
    return { errors: problem.errors as ErrorItem[] };
  }
  if (error.status === 400 && isFieldErrors(problem?.errors)) {
    // The detail too, when sent: pages that show only a message keep showing it.
    const detail = problem.detail;
    return typeof detail === 'string' && detail !== '' ? { fieldErrors: problem.errors, message: detail } : { fieldErrors: problem.errors };
  }
  if (typeof problem?.detail === 'string' && problem.detail !== '') {
    return { message: problem.detail };
  }
  return { message: UNREACHABLE };
}

/** A non-empty `{ field: [messages] }` object. */
function isFieldErrors(errors: unknown): errors is Record<string, string[]> {
  if (typeof errors !== 'object' || errors === null || Array.isArray(errors)) {
    return false;
  }
  const entries = Object.values(errors);
  return entries.length > 0 && entries.every((messages) => Array.isArray(messages) && messages.every((m) => typeof m === 'string'));
}

function parseProblem(text: string): { errors?: unknown; detail?: unknown } | null {
  try {
    const parsed: unknown = JSON.parse(text);
    return typeof parsed === 'object' && parsed !== null ? parsed : null;
  } catch {
    return null;
  }
}
