import { DecimalPipe } from '@angular/common';
import {
  afterRenderEffect,
  Component,
  computed,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { form, FormField, FormRoot, TreeValidationResult } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import {
  HousesResource,
  ProjectsResource,
  ProjectsService,
  ProjectSummaryResponse,
} from '../api/generated';
import { send } from '../core/send';
import { toUserMessage } from '../core/user-message';
import { validationErrors } from '../core/validation-errors';

interface NewProject {
  name: string;
  customer: string;
  houseId: string;
}

const emptyProject: NewProject = { name: '', customer: '', houseId: '' };

@Component({
  selector: 'app-projects-page',
  imports: [DecimalPipe, FormField, FormRoot, RouterLink],
  templateUrl: './projects-page.html',
  styleUrl: './projects-page.css',
})
export class ProjectsPage {
  private readonly service = inject(ProjectsService);
  private readonly router = inject(Router);

  protected readonly projects = inject(ProjectsResource).listProjects();
  protected readonly houses = inject(HousesResource).listHouses();
  // value() of a resource throws while it is in an error state
  protected readonly projectList = computed(() =>
    this.projects.hasValue() ? this.projects.value() : [],
  );
  protected readonly houseList = computed(() =>
    this.houses.hasValue() ? this.houses.value() : [],
  );

  protected readonly pendingDelete = signal<ProjectSummaryResponse | undefined>(undefined);
  private readonly deleting = signal(false);
  /** One delete at a time, until the list shows its result: a reload that is still running ignores another one. */
  protected readonly canDelete = computed(() => !this.deleting() && !this.projects.isLoading());
  protected readonly status = signal('');
  private readonly failure = signal<string | undefined>(undefined);

  private readonly draft = signal<NewProject>(emptyProject);
  protected readonly projectForm = form(this.draft, {
    submission: { action: () => this.create() },
  });

  protected readonly errorMessage = computed(() => {
    const error = this.projects.error() ?? this.houses.error();
    return this.failure() ?? (error && toUserMessage(error));
  });

  private readonly confirmDelete = viewChild<ElementRef<HTMLButtonElement>>('confirmDelete');

  constructor() {
    // The delete button disappears while asking for confirmation, so the focus moves to the answer
    afterRenderEffect(() => {
      this.confirmDelete()?.nativeElement.focus();
    });
  }

  protected async remove(project: ProjectSummaryResponse): Promise<void> {
    this.pendingDelete.set(undefined);
    this.clearMessages();
    this.deleting.set(true);
    try {
      await send(this.service.deleteProject(project.id));
      this.status.set(`„${project.name}“ wurde gelöscht.`);
    } catch (error) {
      this.failure.set(toUserMessage(error));
    } finally {
      this.deleting.set(false);
    }
    this.projects.reload();
  }

  /** A new project has no panels yet; they are placed on its own page, which opens next. */
  private async create(): Promise<TreeValidationResult> {
    this.clearMessages();
    try {
      const created = await send(this.service.createProject({ ...this.draft(), panels: [] }));
      await this.router.navigate(['/projekte', created.id]);
      return undefined;
    } catch (error) {
      const errors = validationErrors(error);
      const fieldErrors = Object.entries(errors).flatMap(([key, messages]) =>
        isNewProjectKey(key)
          ? messages.map((message) => ({
              fieldTree: this.projectForm[key],
              kind: 'server',
              message,
            }))
          : [],
      );
      if (fieldErrors.length === 0) {
        this.failure.set(toUserMessage(error));
      }
      return fieldErrors;
    }
  }

  private clearMessages(): void {
    this.status.set('');
    this.failure.set(undefined);
  }
}

function isNewProjectKey(key: string): key is keyof NewProject {
  return Object.hasOwn(emptyProject, key);
}
