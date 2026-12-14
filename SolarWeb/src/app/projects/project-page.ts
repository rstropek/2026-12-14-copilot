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
import { conflicts, faceOutline, panelArea } from './editor/geometry';
import { HouseView } from './editor/house-view';
import { PanelView } from './editor/panel-view';
import { PanelMove, PanelPlacement, RoofEditor } from './editor/roof-editor';

interface PanelDraft {
  panelTypeId: string;
  roofFaceId: string;
  xMm: number;
  yMm: number;
  orientation: PanelOrientation;
}

interface ProjectDraft {
  name: string;
  customer: string;
  houseId: string;
  panels: PanelDraft[];
}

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
  imports: [FormField, FormRoot, RouterLink, HouseView, RoofEditor],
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
  protected readonly roofFaces = computed(
    () => this.house()?.faces.filter((face) => face.kind === 'Roof') ?? [],
  );
  /** Stays on its roof face while the house stays; starts at the first roof face of another house. */
  protected readonly selectedRoofId = linkedSignal<{ id: string }[], string | undefined>({
    source: this.roofFaces,
    computation: (roofs, previous) =>
      roofs.find((roof) => roof.id === previous?.value)?.id ?? roofs[0]?.id,
  });
  protected readonly selectedRoof = computed(() =>
    this.roofFaces().find((roof) => roof.id === this.selectedRoofId()),
  );
  private readonly outlines = computed(() => {
    const house = this.house();
    return new Map(
      house ? this.roofFaces().map((roof) => [roof.id, faceOutline(house, roof)] as const) : [],
    );
  });
  protected readonly selectedOutline = computed(() =>
    this.outlines().get(this.selectedRoofId() ?? ''),
  );
  /** Index of a panel in the project. */
  protected readonly selectedPanel = signal<number | undefined>(undefined);

  /** The unsaved panels, as both views show them. */
  protected readonly panelViews = computed<PanelView[]>(() => {
    const panelTypes = new Map(this.panelTypeList().map((panelType) => [panelType.id, panelType]));
    const panels = this.draft().panels.map((panel) => {
      const panelType = panelTypes.get(panel.panelTypeId);
      return { panel, panelType, area: panelType && panelArea(panel, panelType) };
    });
    const found = conflicts(
      panels.map(({ panel, area }) => ({ roofFaceId: panel.roofFaceId, area })),
      this.outlines(),
    );
    return panels.flatMap(({ panel, panelType, area }, index) =>
      panelType && area
        ? [
            {
              index,
              roofFaceId: panel.roofFaceId,
              panelTypeName: panelType.name,
              area,
              conflict: found.has(index),
            },
          ]
        : [],
    );
  });
  protected readonly roofPanelViews = computed(() =>
    this.panelViews().filter((panel) => panel.roofFaceId === this.selectedRoofId()),
  );
  protected readonly conflictCount = computed(
    () => this.panelViews().filter((panel) => panel.conflict).length,
  );
  /** Messages of the backend for single panels, by panel number. */
  protected readonly panelErrors = computed(() =>
    this.draft().panels.flatMap((_, index) => {
      const messages = (this.projectForm.panels[index]?.().errorSummary() ?? []).map(
        (error) => error.message ?? '',
      );
      return messages.length > 0 ? [{ number: index + 1, text: messages.join(' ') }] : [];
    }),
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
    this.selectedPanel.set(undefined);
    this.draft.update((draft) => ({ ...draft, houseId: id, panels: [] }));
  }

  protected selectRoof(id: string): void {
    this.selectedRoofId.set(id);
    this.selectedPanel.set(undefined);
  }

  protected place(placement: PanelPlacement): void {
    const roofFaceId = this.selectedRoofId();
    if (roofFaceId === undefined) {
      return;
    }
    this.selectedPanel.set(this.draft().panels.length);
    this.draft.update((draft) => ({
      ...draft,
      panels: [...draft.panels, { ...placement, roofFaceId, orientation: 'Portrait' }],
    }));
  }

  protected move({ index, xMm, yMm }: PanelMove): void {
    this.updatePanel(index, (panel) => ({ ...panel, xMm, yMm }));
  }

  protected turn({ index, xMm, yMm }: PanelMove): void {
    this.updatePanel(index, (panel) => ({
      ...panel,
      xMm,
      yMm,
      orientation: panel.orientation === 'Portrait' ? 'Landscape' : 'Portrait',
    }));
  }

  protected remove(index: number): void {
    this.selectedPanel.set(undefined);
    this.draft.update((draft) => ({
      ...draft,
      panels: draft.panels.filter((_, i) => i !== index),
    }));
  }

  private updatePanel(index: number, change: (panel: PanelDraft) => PanelDraft): void {
    this.draft.update((draft) => ({
      ...draft,
      panels: draft.panels.map((panel, i) => (i === index ? change(panel) : panel)),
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

  /** The backend validates; its messages are shown at the fields they belong to, panels below the editor. */
  private toFieldErrors(error: unknown): ValidationError.WithFieldTree[] {
    return Object.entries(validationErrors(error)).flatMap(([key, messages]) => {
      const fieldTree = this.fieldOf(key);
      return fieldTree ? messages.map((message) => ({ fieldTree, kind: 'server', message })) : [];
    });
  }

  /** `panels[2]` is about the place of a panel on its roof, `panels[2].roofFaceId` about one value. */
  private fieldOf(key: string): FieldTree<unknown> | undefined {
    const panel = /^panels\[(\d+)\](?:\.(\w+))?$/.exec(key);
    if (panel) {
      const panelField = this.projectForm.panels[Number(panel[1])];
      const property = panel[2] as keyof PanelDraft | undefined;
      if (!panelField || property === undefined) {
        return panelField;
      }
      return Object.hasOwn(panelField().value(), property) ? panelField[property] : undefined;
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
