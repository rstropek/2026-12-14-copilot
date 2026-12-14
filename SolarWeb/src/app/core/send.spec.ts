import { HttpClient, HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { send } from './send';

describe('send', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
  });

  it('resolves with the response', async () => {
    const response = send(TestBed.inject(HttpClient).post('/api/things', { name: 'a' }));
    TestBed.inject(HttpTestingController).expectOne('/api/things').flush({ id: 1 });

    await expect(response).resolves.toEqual({ id: 1 });
  });

  it('rejects when the API reports an error', async () => {
    const response = send(TestBed.inject(HttpClient).delete('/api/things/1'));
    TestBed.inject(HttpTestingController)
      .expectOne('/api/things/1')
      .flush(null, { status: 409, statusText: 'Conflict' });

    await expect(response).rejects.toBeInstanceOf(HttpErrorResponse);
  });
});
