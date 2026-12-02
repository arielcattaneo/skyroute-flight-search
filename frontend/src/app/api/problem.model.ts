/*
 * Error bodies, as ASP.NET Core writes them: RFC 9457 problem details.
 */

/** A problem: its `type` tells one kind apart from another. Mirrors `ProblemDetails`. */
export interface ProblemDetails {
  readonly type?: string;
  readonly title?: string;
  readonly status?: number;
  readonly detail?: string;
}

/**
 * The body of a 400 answer: `ValidationProblemDetails`, with the errors keyed
 * by query parameter name for a search, and by the JSON path of the field for
 * a request body ("travellers[1].documentNumber").
 */
export interface ValidationProblem extends ProblemDetails {
  readonly errors: Readonly<Record<string, readonly string[]>>;
}

/** Whether an error body is a `ValidationProblem`. */
export function isValidationProblem(body: unknown): body is ValidationProblem {
  return (
    typeof body === 'object' &&
    body !== null &&
    typeof (body as ValidationProblem).errors === 'object'
  );
}

/** Whether an error body is a problem of the given `type`. */
export function isProblemOfType(body: unknown, type: string): body is ProblemDetails {
  return typeof body === 'object' && body !== null && (body as ProblemDetails).type === type;
}
