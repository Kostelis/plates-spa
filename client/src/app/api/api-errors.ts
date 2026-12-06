import { ApiException } from './plates-api';

/**
 * One item of a 400's `errors` list. Not in the OpenAPI document (the API documents its 400 as plain
 * ProblemDetails), so declared here. It covers both shapes the API sends: the engine's rule 1 error
 * (`exerciseId?`, `setNumber?`, `message`) and the request error (`exerciseIndex?`, `exerciseId?`, `message`).
 */
export interface ApiErrorItem {
  message: string;
  exerciseId?: string;
  setNumber?: number;
  exerciseIndex?: number;
}

/** What a page shows for a failed request: the 400's errors, or one message. */
export interface PageError {
  errors?: ApiErrorItem[];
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
    return { errors: problem.errors as ApiErrorItem[] };
  }
  if (typeof problem?.detail === 'string' && problem.detail !== '') {
    return { message: problem.detail };
  }
  return { message: UNREACHABLE };
}

function parseProblem(text: string): { errors?: unknown; detail?: unknown } | null {
  try {
    const parsed: unknown = JSON.parse(text);
    return typeof parsed === 'object' && parsed !== null ? parsed : null;
  } catch {
    return null;
  }
}
