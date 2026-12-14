import { HttpErrorResponse } from '@angular/common/http';

/** The messages of a 400 validation problem by JSON property path, for example `panels[2].roofFaceId`. */
export function validationErrors(error: unknown): Record<string, string[]> {
  if (!(error instanceof HttpErrorResponse) || error.status !== 400) {
    return {};
  }
  return (error.error as { errors?: Record<string, string[]> } | null)?.errors ?? {};
}
