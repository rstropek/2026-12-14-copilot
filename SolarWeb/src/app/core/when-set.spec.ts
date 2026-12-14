import { resource, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { whenSet } from './when-set';

describe('whenSet', () => {
  it('keeps a resource idle until the value is set', async () => {
    const id = signal<string | undefined>(undefined);
    const param = whenSet(id);
    const loader = vi.fn(({ params }: { params: string }) => Promise.resolve(`loaded ${params}`));
    const result = TestBed.runInInjectionContext(() => resource({ params: () => param(), loader }));

    TestBed.tick();
    expect(result.status()).toBe('idle');
    expect(loader).not.toHaveBeenCalled();

    id.set('a');
    TestBed.tick();
    await vi.waitFor(() => {
      expect(result.status()).toBe('resolved');
    });
    expect(result.value()).toBe('loaded a');
  });
});
