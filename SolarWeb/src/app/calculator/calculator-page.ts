import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { debounce, form, FormField } from '@angular/forms/signals';
import { CalculatorResource } from '../api/generated';
import { toUserMessage } from '../core/user-message';
import { whenSet } from '../core/when-set';

interface Operands {
  a: number | null;
  b: number | null;
}

@Component({
  selector: 'app-calculator-page',
  imports: [DecimalPipe, FormField],
  templateUrl: './calculator-page.html',
  styleUrl: './calculator-page.css',
})
export class CalculatorPage {
  private readonly operands = signal<Operands>({ a: null, b: null });

  protected readonly operandsForm = form(this.operands, (path) => {
    debounce(path, 200);
  });

  // Sends a new request when an operand changes and cancels the previous one
  protected readonly sum = inject(CalculatorResource).getSum(
    whenSet(() => this.operands().a),
    whenSet(() => this.operands().b),
  );

  protected readonly errorMessage = computed(() => {
    const error = this.sum.error();
    return error && toUserMessage(error);
  });
}
