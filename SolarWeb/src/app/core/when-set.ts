import { computed, ResourceParamsStatus, Signal } from '@angular/core';

/** Parameter for a generated *Resource: no request is sent while the value is missing. */
export function whenSet<T>(value: () => T | null | undefined): Signal<T> {
  return computed(() => {
    const current = value();
    if (current === null || current === undefined) {
      throw ResourceParamsStatus.IDLE;
    }
    return current;
  });
}
