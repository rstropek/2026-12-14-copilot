import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  afterRenderEffect,
  Component,
  computed,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import {
  form,
  FormField,
  FormRoot,
  TreeValidationResult,
  ValidationError,
} from '@angular/forms/signals';
import {
  PanelTypeRequest,
  PanelTypeResponse,
  PanelTypesResource,
  PanelTypesService,
} from '../api/generated';
import { send } from '../core/send';
import { toUserMessage } from '../core/user-message';

interface PanelTypeDraft {
  name: string;
  widthMm: number | null;
  heightMm: number | null;
  powerWp: number | null;
  weightKg: number | null;
  priceEur: number | null;
}

const emptyDraft: PanelTypeDraft = {
  name: '',
  widthMm: null,
  heightMm: null,
  powerWp: null,
  weightKg: null,
  priceEur: null,
};

@Component({
  selector: 'app-panels-page',
  imports: [DecimalPipe, FormField, FormRoot],
  templateUrl: './panels-page.html',
  styleUrl: './panels-page.css',
})
export class PanelsPage {
  private readonly service = inject(PanelTypesService);

  protected readonly panelTypes = inject(PanelTypesResource).listPanelTypes();

  /** The panel type in the form; undefined while creating a new one. */
  protected readonly editing = signal<PanelTypeResponse | undefined>(undefined);
  protected readonly pendingDelete = signal<PanelTypeResponse | undefined>(undefined);
  protected readonly status = signal('');
  private readonly failure = signal<string | undefined>(undefined);

  private readonly draft = signal<PanelTypeDraft>(emptyDraft);
  protected readonly panelForm = form(this.draft, {
    submission: { action: () => this.save() },
  });

  protected readonly errorMessage = computed(() => {
    const error = this.panelTypes.error();
    return this.failure() ?? (error && toUserMessage(error));
  });

  private readonly confirmDelete = viewChild<ElementRef<HTMLButtonElement>>('confirmDelete');

  constructor() {
    // The delete button disappears while asking for confirmation, so the focus moves to the answer
    afterRenderEffect(() => {
      this.confirmDelete()?.nativeElement.focus();
    });
  }

  protected startNew(): void {
    this.show(undefined, emptyDraft);
  }

  protected startEdit(panelType: PanelTypeResponse): void {
    const { name, widthMm, heightMm, powerWp, weightKg, priceEur } = panelType;
    this.show(panelType, { name, widthMm, heightMm, powerWp, weightKg, priceEur });
  }

  protected async remove(panelType: PanelTypeResponse): Promise<void> {
    this.pendingDelete.set(undefined);
    this.clearMessages();
    try {
      await send(this.service.deletePanelType(panelType.id));
      if (this.editing()?.id === panelType.id) {
        this.startNew();
      }
      this.status.set(`„${panelType.name}“ wurde gelöscht.`);
    } catch (error) {
      this.failure.set(toUserMessage(error));
    }
    this.panelTypes.reload();
  }

  private async save(): Promise<TreeValidationResult> {
    const id = this.editing()?.id;
    const request: PanelTypeRequest = this.draft();
    this.clearMessages();
    try {
      const saved = await send(
        id === undefined
          ? this.service.createPanelType(request)
          : this.service.updatePanelType(id, request),
      );
      this.startEdit(saved);
      this.status.set(`„${saved.name}“ wurde gespeichert.`);
      return undefined;
    } catch (error) {
      const fieldErrors = this.toFieldErrors(error);
      if (fieldErrors.length === 0) {
        this.failure.set(toUserMessage(error));
      }
      return fieldErrors;
    } finally {
      this.panelTypes.reload();
    }
  }

  /** The backend validates; its messages are shown at the fields they belong to. */
  private toFieldErrors(error: unknown): ValidationError.WithFieldTree[] {
    if (!(error instanceof HttpErrorResponse) || error.status !== 400) {
      return [];
    }
    const errors = (error.error as { errors?: Record<string, string[]> } | null)?.errors ?? {};
    return Object.entries(errors).flatMap(([key, messages]) =>
      isDraftKey(key)
        ? messages.map((message) => ({ fieldTree: this.panelForm[key], kind: 'server', message }))
        : [],
    );
  }

  private show(panelType: PanelTypeResponse | undefined, draft: PanelTypeDraft): void {
    this.editing.set(panelType);
    this.panelForm().reset(draft);
    this.clearMessages();
  }

  private clearMessages(): void {
    this.status.set('');
    this.failure.set(undefined);
  }
}

function isDraftKey(key: string): key is keyof PanelTypeDraft {
  return Object.hasOwn(emptyDraft, key);
}
