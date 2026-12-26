import { DeleteButtonComponent } from '../../shared/delete-button';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { marked } from 'marked';
import { AuthService } from '../../core/auth/auth.service';
import { describeError } from '../../core/auth/problem-details';
import { ContentService, Material, MaterialFolder } from '../../core/content/content.service';
import {
  AssistantService,
  MaterialIndexStatus,
  MaterialSummary,
} from '../../core/intelligence/assistant.service';
import { TeachingAssignment } from '../../core/school/school.models';

@Component({
  selector: 'app-materials',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, DatePipe, DecimalPipe, DeleteButtonComponent],
  styleUrl: './materials.scss',
  templateUrl: './materials.html',
})
export class MaterialsComponent implements OnInit {
  private readonly content = inject(ContentService);
  private readonly assistant = inject(AssistantService);
  private readonly auth = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly assignments = signal<readonly TeachingAssignment[]>([]);
  protected readonly folders = signal<readonly MaterialFolder[]>([]);
  protected readonly materials = signal<readonly Material[]>([]);
  protected readonly selectedAssignmentId = signal<string>('');
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly pickedFile = signal<File | null>(null);
  protected readonly summary = signal<MaterialSummary | null>(null);
  protected readonly summarising = signal<string | null>(null);
  protected readonly summaryError = signal<string | null>(null);
  protected readonly indexStates = signal<ReadonlyMap<string, MaterialIndexStatus>>(new Map());

  protected readonly formOpen = signal(false);

  protected readonly summaryOpen = computed(
    () => this.summarising() !== null || this.summary() !== null || this.summaryError() !== null,
  );

  protected readonly summarisingTitle = computed(() => {
    const id = this.summarising();
    return id ? (this.materials().find((item) => item.id === id)?.title ?? '') : '';
  });

  protected readonly summaryHtml = computed(() => {
    const current = this.summary();
    return current ? (marked.parse(current.text, { async: false }) as string) : '';
  });

  protected readonly canManage = computed(() => {
    const role = this.auth.role();
    return role === 'Teacher' || role === 'Admin';
  });

  protected readonly visibleFolders = computed(() =>
    this.folders().filter((folder) => folder.teachingAssignmentId === this.selectedAssignmentId()),
  );

  protected readonly visibleMaterials = computed(() =>
    this.materials().filter((item) => item.teachingAssignmentId === this.selectedAssignmentId()),
  );

  protected readonly uploadForm = this.formBuilder.nonNullable.group({
    title: [''],
    folderId: [''],
  });

  protected readonly linkForm = this.formBuilder.nonNullable.group({
    url: ['', [Validators.required]],
    title: [''],
  });

  protected readonly folderForm = this.formBuilder.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(120)]],
  });

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);

    try {
      const [view, states] = await Promise.all([this.content.list(), this.assistant.states()]);
      this.assignments.set(view.assignments);
      this.folders.set(view.folders);
      this.materials.set(view.materials);
      this.indexStates.set(new Map(states.map((state) => [state.materialId, state.status])));

      if (!this.selectedAssignmentId() && view.assignments.length > 0) {
        this.selectedAssignmentId.set(view.assignments[0].id);
      }
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected selectAssignment(id: string): void {
    this.selectedAssignmentId.set(id);
    this.closeSummary();
  }

  protected toggleForm(): void {
    this.formOpen.update((open) => !open);
  }

  private flash(message: string): void {
    this.notice.set(message);
    setTimeout(() => {
      if (this.notice() === message) {
        this.notice.set(null);
      }
    }, 4000);
  }

  protected closeSummary(): void {
    this.summary.set(null);
    this.summaryError.set(null);
  }

  protected indexStatus(material: Material): MaterialIndexStatus {
    return this.indexStates().get(material.id) ?? 'pending';
  }

  protected canSummarise(material: Material): boolean {
    return this.indexStatus(material) === 'indexed';
  }

  protected indexHint(material: Material): string | null {
    switch (this.indexStatus(material)) {
      case 'pending':
        return 'Подготвя се за ИИ';
      case 'unsupported':
        return 'Форматът не се разчита';
      case 'empty':
        return 'Няма разчетен текст';
      case 'failed':
        return 'Обработката не успя';
      default:
        return null;
    }
  }

  protected async summarise(material: Material): Promise<void> {
    if (this.summarising()) {
      return;
    }

    const assignmentId = this.selectedAssignmentId();

    this.summarising.set(material.id);
    this.summary.set(null);
    this.summaryError.set(null);

    try {
      const result = await this.assistant.summarise(material.id);

      if (this.selectedAssignmentId() === assignmentId) {
        this.summary.set(result);
      }
    } catch (error) {
      if (this.selectedAssignmentId() === assignmentId) {
        this.summaryError.set(describeError(error));
      }
    } finally {
      if (this.summarising() === material.id) {
        this.summarising.set(null);
      }
    }
  }

  protected onFilePicked(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.pickedFile.set(input.files?.item(0) ?? null);
  }

  protected folderName(folderId: string | null): string | null {
    return this.folders().find((folder) => folder.id === folderId)?.name ?? null;
  }

  protected async upload(): Promise<void> {
    const file = this.pickedFile();
    const assignmentId = this.selectedAssignmentId();

    if (!file || !assignmentId || this.busy()) {
      return;
    }

    await this.run(async () => {
      const { title, folderId } = this.uploadForm.getRawValue();
      await this.content.upload(assignmentId, file, title.trim() || file.name, folderId || null);
      this.uploadForm.reset();
      this.pickedFile.set(null);
      this.flash('Материалът е качен.');
    });
  }

  protected async addLink(): Promise<void> {
    const assignmentId = this.selectedAssignmentId();

    if (this.linkForm.invalid || !assignmentId || this.busy()) {
      this.linkForm.markAllAsTouched();
      return;
    }

    await this.run(async () => {
      const { url, title } = this.linkForm.getRawValue();
      await this.content.addLink(assignmentId, url, title.trim() || url, null);
      this.linkForm.reset();
      this.flash('Връзката е добавена.');
    });
  }

  protected async createFolder(): Promise<void> {
    const assignmentId = this.selectedAssignmentId();

    if (this.folderForm.invalid || !assignmentId || this.busy()) {
      this.folderForm.markAllAsTouched();
      return;
    }

    await this.run(async () => {
      await this.content.createFolder(assignmentId, this.folderForm.getRawValue().name);
      this.folderForm.reset();
      this.flash('Папката е създадена.');
    });
  }

  protected async remove(material: Material): Promise<void> {
    await this.run(async () => {
      await this.content.remove(material.id);
      this.flash('Материалът е премахнат.');
    });
  }

  protected async download(material: Material): Promise<void> {
    this.error.set(null);
    try {
      await this.content.download(material);
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);

    try {
      await action();
      await this.load();
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }
}
