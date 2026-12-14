import { firstValueFrom, Observable } from 'rxjs';

/** Sends a writing request (POST, PUT, DELETE) of a generated *Service. Read with a *Resource instead. */
export function send<T>(request: Observable<T>): Promise<T> {
  return firstValueFrom(request);
}
