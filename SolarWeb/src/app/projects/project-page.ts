import { HttpErrorResponse } from '@angular/common/http';
import {
  afterRenderEffect,
  Component,
  computed,
  ElementRef,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import {
  FieldTree,
  form,
  FormField,
  FormRoot,
  TreeValidationResult,
  ValidationError,
} from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import {
  HousesResource,
  PanelOrientation,
  PanelTypesResource,
  ProjectRequest,
  ProjectResponse,
  ProjectsResource,
  ProjectsService,
} from '../api/generated';
import { send } from '../core/send';
import { toUserMessage } from '../core/user-message';
import { validationErrors } from '../core/validation-errors';

interface PanelDraft {
  panelTypeId: string;
  roofFaceId: string;
  xMm: number | null;
  yMm: number | null;
  orientation: PanelOrientation;
}

interface ProjectDraft {
  name: string;
  customer: string;
  houseId: string;
  panels: PanelDraft[];
}

const orientations: { value: PanelOrientation; label: string }[] = [
  { value: 'Portrait', label: 'Hochformat' },
  { value: 'Landscape', label: 'Querformat' },
];

function toDraft(project: ProjectResponse | undefined): ProjectDraft {
  return {
    name: project?.name ?? '',
    customer: project?.customer ?? '',
    houseId: project?.houseId ?? '',
    panels: (project?.panels ?? []).map((panel) => ({ ...panel })),
  };
}

@Component({
  selector: 'app-project-page',
  imports: [FormField, FormRoot, RouterLink],
  templateUrl: './project-page.html',
  styleUrl: './project-page.css',
})
export class ProjectPage {
  /** From the route /projekte/:id */
  readonly id = input.required<string>();

  private readonly service = inject(ProjectsService);

  protected readonly project = inject(ProjectsResource).getProject(this.id);
  protected readonly houses = inject(HousesResource).listHouses();
  protected readonly panelTypes = inject(PanelTypesResource).listPanelTypes();
  protected readonly orientations = orientations;

  // value() of a resource throws while it is in an error state
  protected readonly saved = computed(() =>
    this.project.hasValue() ? this.project.value() : undefined,
  );
  protected readonly houseList = computed(() =>
    this.houses.hasValue() ? this.houses.value() : [],
  );
  protected readonly panelTypeList = computed(() =>
    this.panelTypes.hasValue() ? this.panelTypes.value() : [],
  );

  /** Starts again from the saved project whenever it is (re)loaded. */
  private readonly draft = linkedSignal(() => toDraft(this.saved()));
  protected readonly projectForm = form(this.draft, {
    submission: { action: () => this.save() },
  });

  protected readonly house = computed(() =>
    this.houseList().find((house) => house.id === this.draft().houseId),
  );
  /** A house the user chose, while asking whether its panels may be removed. */
  protected readonly pendingHouse = signal<{ id: string; name: string } | undefined>(undefined);
  protected readonly shownHouseId = computed(() => this.pendingHouse()?.id ?? this.draft().houseId);

  protected readonly status = signal('');
  protected readonly busy = computed(
    () => this.projectForm().submitting() || this.project.isLoading(),
  );
  private readonly failure = signal<string | undefined>(undefined);
  protected readonly notFound = computed(() => {
    const error = this.project.error();
    return error instanceof HttpErrorResponse && error.status === 404;
  });
  protected readonly errorMessage = computed(() => {
    const error = this.project.error() ?? this.houses.error() ?? this.panelTypes.error();
    return this.failure() ?? (error && !this.notFound() ? toUserMessage(error) : undefined);
  });

  private readonly confirmHouse = viewChild<ElementRef<HTMLButtonElement>>('confirmHouse');

  constructor() {
    // The house select stays where it is, but the question needs an answer first
    afterRenderEffect(() => {
      this.confirmHouse()?.nativeElement.focus();
    });
  }

  protected chooseHouse(id: string): void {
    const name = this.houseList().find((house) => house.id === id)?.name ?? id;
    if (id === this.draft().houseId) {
      this.pendingHouse.set(undefined);
    } else if (this.draft().panels.length === 0) {
      this.changeHouse(id);
    } else {
      this.pendingHouse.set({ id, name });
    }
  }

  /** Roof faces of one house mean nothing on another, so the panels go. */
  protected changeHouse(id: string): void {
    this.pendingHouse.set(undefined);
    this.draft.update((draft) => ({ ...draft, houseId: id, panels: [] }));
  }

  protected addPanel(): void {
    this.draft.update((draft) => {
      const last = draft.panels.at(-1);
      const panel: PanelDraft = {
        panelTypeId: last?.panelTypeId ?? this.panelTypeList()[0]?.id ?? '',
        roofFaceId: last?.roofFaceId ?? this.house()?.roofFaces[0]?.id ?? '',
        xMm: 0,
        yMm: 0,
        orientation: last?.orientation ?? 'Portrait',
      };
      return { ...draft, panels: [...draft.panels, panel] };
    });
  }

  protected removePanel(index: number): void {
    this.draft.update((draft) => ({
      ...draft,
      panels: draft.panels.filter((_, i) => i !== index),
    }));
  }

  private async save(): Promise<TreeValidationResult> {
    this.clearMessages();
    const { name, customer, houseId, panels } = this.draft();
    const request: ProjectRequest = {
      name,
      customer,
      houseId,
      panels: panels.map(({ panelTypeId, roofFaceId, xMm, yMm, orientation }) => ({
        panelTypeId,
        roofFaceId,
        xMm,
        yMm,
        orientation,
      })),
    };
    try {
      const saved = await send(this.service.updateProject(this.id(), request));
      this.status.set(`„${saved.name}“ wurde gespeichert.`);
      this.project.reload();
      return undefined;
    } catch (error) {
      const fieldErrors = this.toFieldErrors(error);
      if (fieldErrors.length === 0) {
        this.failure.set(toUserMessage(error));
      }
      return fieldErrors;
    }
  }

  /** The backend validates; its messages are shown at the fields they belong to, also in the table. */
  private toFieldErrors(error: unknown): ValidationError.WithFieldTree[] {
    return Object.entries(validationErrors(error)).flatMap(([key, messages]) => {
      const fieldTree = this.fieldOf(key);
      return fieldTree ? messages.map((message) => ({ fieldTree, kind: 'server', message })) : [];
    });
  }

  private fieldOf(key: string): FieldTree<unknown> | undefined {
    const panel = /^panels\[(\d+)\]\.(\w+)$/.exec(key);
    if (panel) {
      const panelField = this.projectForm.panels[Number(panel[1])];
      const property = panel[2] as keyof PanelDraft;
      return panelField && Object.hasOwn(panelField().value(), property)
        ? panelField[property]
        : undefined;
    }
    return key === 'name' || key === 'customer' || key === 'houseId'
      ? this.projectForm[key]
      : undefined;
  }

  private clearMessages(): void {
    this.status.set('');
    this.failure.set(undefined);
  }
}
