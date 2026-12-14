import { HttpErrorResponse } from '@angular/common/http';
import { toUserMessage } from './user-message';

describe('toUserMessage', () => {
  it.each([
    [new HttpErrorResponse({ status: 400 }), 'Bitte prüfen Sie Ihre Eingaben.'],
    [
      new HttpErrorResponse({ status: 409, error: { detail: 'Wird verwendet.' } }),
      'Wird verwendet.',
    ],
    [new HttpErrorResponse({ status: 409 }), 'Es ist ein unerwarteter Fehler aufgetreten.'],
    [new HttpErrorResponse({ status: 0 }), 'Der Server ist nicht erreichbar.'],
    [new HttpErrorResponse({ status: 500 }), 'Es ist ein unerwarteter Fehler aufgetreten.'],
    [new Error('boom'), 'Es ist ein unerwarteter Fehler aufgetreten.'],
  ])('%s → %s', (error, expected) => {
    expect(toUserMessage(error)).toBe(expected);
  });
});
