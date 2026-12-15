import { HttpErrorResponse } from '@angular/common/http';

// Turns an HTTP error into a message for the user.
// The API answers errors with ProblemDetails ({ title, detail }); `detail` is the specific reason.
export function toErrorMessage(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) {
    return 'Something went wrong. Please try again.';
  }

  if (error.status === 0) {
    return 'Cannot reach the server. Please check your connection and try again.';
  }

  const body = error.error as { detail?: string; title?: string } | null;
  return body?.detail || body?.title || `Request failed (${error.status}).`;
}
