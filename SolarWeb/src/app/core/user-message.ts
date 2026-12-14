import { HttpErrorResponse } from '@angular/common/http';

/** German text for an error of an API call. */
export function toUserMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 400) {
      return 'Bitte prüfen Sie Ihre Eingaben.';
    }
    // A conflict explains itself, for example which projects still use a panel type
    const detail = (error.error as { detail?: unknown } | null)?.detail;
    if (error.status === 409 && typeof detail === 'string') {
      return detail;
    }
    // The dev server proxy answers 502-504 when the backend is not running
    if (error.status === 0 || (error.status >= 502 && error.status <= 504)) {
      return 'Der Server ist nicht erreichbar.';
    }
  }
  return 'Es ist ein unerwarteter Fehler aufgetreten.';
}
