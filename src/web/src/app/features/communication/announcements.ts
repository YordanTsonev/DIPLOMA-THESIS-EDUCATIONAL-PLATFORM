import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { UserRole } from '../../core/auth/auth.models';
import { describeError } from '../../core/auth/problem-details';
import {
  Announcement,
  AnnouncementTarget,
  CommunicationService,
} from '../../core/communication/communication.service';

const SCHOOL = 'school';

@Component({
  selector: 'app-announcements',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, ReactiveFormsModule, RouterLink],
  styleUrl: './announcements.scss',
  templateUrl: './announcements.html',
})
export class AnnouncementsComponent implements OnInit {
  private readonly communication = inject(CommunicationService);
  private readonly auth = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly school = SCHOOL;
  protected readonly announcements = signal<readonly Announcement[]>([]);
  protected readonly targets = signal<readonly AnnouncementTarget[]>([]);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly flash = signal<string | null>(null);
  protected readonly composing = signal(false);

  protected readonly mayPublish = computed(() => {
    const role = this.auth.role();
    return role === UserRole.Teacher || role === UserRole.Admin;
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    target: [SCHOOL, Validators.required],
    title: ['', [Validators.required, Validators.maxLength(160)]],
    body: ['', [Validators.required, Validators.maxLength(4000)]],
  });

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected toggle(): void {
    this.composing.update((open) => !open);
    this.flash.set(null);
  }

  protected async publish(): Promise<void> {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const { target, title, body } = this.form.getRawValue();

    this.saving.set(true);
    this.error.set(null);

    try {
      const published = await this.communication.publish(
        target === SCHOOL ? null : target,
        title,
        body,
      );

      this.announcements.update((items) => [published, ...items]);
      this.form.reset({ target: SCHOOL, title: '', body: '' });
      this.composing.set(false);
      this.flash.set(`Съобщението стигна до ${published.recipientCount} души.`);
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.saving.set(false);
    }
  }

  protected audience(announcement: Announcement): string {
    return announcement.schoolClassName ?? 'Цялото училище';
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);

    try {
      this.announcements.set(await this.communication.list());

      if (this.mayPublish()) {
        this.targets.set(await this.communication.targets());
      }
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.loading.set(false);
    }
  }
}
