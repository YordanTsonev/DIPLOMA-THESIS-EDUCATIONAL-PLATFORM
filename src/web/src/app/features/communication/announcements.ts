import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { describeError } from '../../core/auth/problem-details';
import { ClassStudent } from '../../core/school/school.models';
import { SchoolService } from '../../core/school/school.service';
import {
  AUDIENCE_LABELS,
  Announcement,
  AnnouncementTargets,
  CommunicationService,
} from '../../core/communication/communication.service';

@Component({
  selector: 'app-announcements',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, ReactiveFormsModule, RouterLink],
  styleUrl: './announcements.scss',
  templateUrl: './announcements.html',
})
export class AnnouncementsComponent implements OnInit {
  private readonly communication = inject(CommunicationService);
  private readonly school = inject(SchoolService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly labels = AUDIENCE_LABELS;
  protected readonly announcements = signal<readonly Announcement[]>([]);
  protected readonly targets = signal<AnnouncementTargets | null>(null);
  protected readonly classStudents = signal<readonly ClassStudent[]>([]);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly flash = signal<string | null>(null);
  protected readonly composing = signal(false);

  protected readonly mayPublish = computed(() => (this.targets()?.audiences.length ?? 0) > 0);

  protected readonly form = this.formBuilder.nonNullable.group({
    audience: ['School', Validators.required],
    schoolClassId: [''],
    recipientUserId: [''],
    title: ['', [Validators.required, Validators.maxLength(160)]],
    body: ['', [Validators.required, Validators.maxLength(4000)]],
  });

  protected readonly audience = signal('School');
  protected readonly pickedClass = signal('');

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected toggle(): void {
    this.composing.update((open) => !open);
    this.flash.set(null);
  }

  protected chooseAudience(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;

    this.audience.set(value);
    this.pickedClass.set('');
    this.classStudents.set([]);
    this.form.patchValue({ schoolClassId: '', recipientUserId: '' });
  }

  protected async chooseClass(event: Event): Promise<void> {
    const value = (event.target as HTMLSelectElement).value;

    this.pickedClass.set(value);
    this.form.patchValue({ schoolClassId: value, recipientUserId: '' });
    this.classStudents.set([]);

    if (this.audience() === 'Student' && value !== '') {
      try {
        this.classStudents.set(await this.school.classStudents(value));
      } catch (failure) {
        this.error.set(describeError(failure));
      }
    }
  }

  protected needsClass(): boolean {
    return this.audience() === 'SchoolClass' || this.audience() === 'Student';
  }

  protected async publish(): Promise<void> {
    const { audience, schoolClassId, recipientUserId, title, body } = this.form.getRawValue();

    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    if (audience === 'SchoolClass' && schoolClassId === '') {
      this.error.set('Изберете клас.');
      return;
    }

    if ((audience === 'Teacher' || audience === 'Student') && recipientUserId === '') {
      this.error.set('Изберете получател.');
      return;
    }

    this.saving.set(true);
    this.error.set(null);

    try {
      const published = await this.communication.publish({
        audience,
        schoolClassId: audience === 'SchoolClass' ? schoolClassId : null,
        recipientUserId: recipientUserId === '' ? null : recipientUserId,
        title,
        body,
      });

      this.announcements.update((items) => [published, ...items]);
      this.reset();
      this.composing.set(false);
      this.flash.set(`Съобщението стигна до ${published.recipientCount} души.`);
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.saving.set(false);
    }
  }

  protected describe(announcement: Announcement): string {
    if (announcement.audience === 'SchoolClass') {
      return announcement.schoolClassName ?? 'Клас';
    }

    if (announcement.audience === 'Teacher' || announcement.audience === 'Student') {
      return `Лично до ${announcement.recipientName}`;
    }

    return this.labels[announcement.audience] ?? 'Цялото училище';
  }

  protected isBroadcast(announcement: Announcement): boolean {
    return announcement.audience === 'School';
  }

  private reset(): void {
    const first = this.targets()?.audiences[0] ?? 'School';

    this.form.reset({
      audience: first,
      schoolClassId: '',
      recipientUserId: '',
      title: '',
      body: '',
    });

    this.audience.set(first);
    this.pickedClass.set('');
    this.classStudents.set([]);
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);

    try {
      const [announcements, targets] = await Promise.all([
        this.communication.list(),
        this.communication.targets(),
      ]);

      this.announcements.set(announcements);
      this.targets.set(targets);

      const first = targets.audiences[0] ?? 'School';

      this.audience.set(first);
      this.form.patchValue({ audience: first });
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.loading.set(false);
    }
  }
}
