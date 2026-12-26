import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  OnDestroy,
  OnInit,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { UserRole } from '../../core/auth/auth.models';
import { describeError } from '../../core/auth/problem-details';
import {
  Announcement,
  AnnouncementReply,
  CommunicationService,
} from '../../core/communication/communication.service';

interface Thread {
  readonly studentUserId: string;
  readonly studentName: string;
  readonly replies: readonly AnnouncementReply[];
}

@Component({
  selector: 'app-announcement-detail',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink, ReactiveFormsModule],
  styleUrl: './announcements.scss',
  templateUrl: './announcement-detail.html',
})
export class AnnouncementDetailComponent implements OnInit, OnDestroy {
  private readonly communication = inject(CommunicationService);
  private readonly auth = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);

  readonly announcementId = input.required<string>();

  protected readonly announcement = signal<Announcement | null>(null);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly editing = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly now = signal(Date.now());
  protected readonly replies = signal<readonly AnnouncementReply[]>([]);
  protected readonly replying = signal(false);
  protected readonly answering = signal<string | null>(null);

  protected readonly threads = computed<readonly Thread[]>(() => {
    const groups = new Map<string, AnnouncementReply[]>();

    for (const reply of this.replies()) {
      const group = groups.get(reply.studentUserId);

      if (group === undefined) {
        groups.set(reply.studentUserId, [reply]);
      } else {
        group.push(reply);
      }
    }

    return [...groups].map(([studentUserId, replies]) => ({
      studentUserId,
      studentName:
        replies.find((reply) => reply.authorUserId === studentUserId)?.authorName ?? 'Ученик',
      replies,
    }));
  });

  protected readonly mayAnswer = computed(
    () => this.auth.user()?.id === this.announcement()?.authorUserId,
  );

  private ticker: ReturnType<typeof setInterval> | null = null;

  protected readonly mayPublish = computed(() => {
    const role = this.auth.role();
    return role === UserRole.Teacher || role === UserRole.Admin;
  });

  protected readonly mayReply = computed(() => this.auth.role() === UserRole.Student);

  protected readonly mayEdit = computed(() => {
    const item = this.announcement();

    if (item === null || this.auth.user()?.id !== item.authorUserId) {
      return false;
    }

    return this.now() <= Date.parse(item.editableUntil);
  });

  protected readonly minutesLeft = computed(() => {
    const item = this.announcement();

    if (item === null) {
      return 0;
    }

    return Math.max(0, Math.ceil((Date.parse(item.editableUntil) - this.now()) / 60000));
  });

  protected readonly form = this.formBuilder.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(160)]],
    body: ['', [Validators.required, Validators.maxLength(4000)]],
  });

  protected readonly replyForm = this.formBuilder.nonNullable.group({
    body: ['', [Validators.required, Validators.maxLength(2000)]],
  });

  async ngOnInit(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);

    try {
      this.announcement.set(await this.communication.find(this.announcementId()));
      this.replies.set(await this.communication.replies(this.announcementId()));
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.loading.set(false);
    }

    this.ticker = setInterval(() => this.now.set(Date.now()), 10000);
  }

  ngOnDestroy(): void {
    if (this.ticker !== null) {
      clearInterval(this.ticker);
    }
  }

  protected start(): void {
    const item = this.announcement();

    if (item === null) {
      return;
    }

    this.form.setValue({ title: item.title, body: item.body });
    this.editing.set(true);
  }

  protected cancel(): void {
    this.editing.set(false);
    this.error.set(null);
  }

  protected async save(): Promise<void> {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    if (!this.mayEdit()) {
      this.editing.set(false);
      this.error.set('Времето за поправка изтече.');
      return;
    }

    const { title, body } = this.form.getRawValue();

    this.saving.set(true);
    this.error.set(null);

    try {
      this.announcement.set(await this.communication.edit(this.announcementId(), title, body));
      this.editing.set(false);
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.saving.set(false);
    }
  }

  protected async post(): Promise<void> {
    if (this.replyForm.invalid || this.replying()) {
      this.replyForm.markAllAsTouched();
      return;
    }

    const { body } = this.replyForm.getRawValue();

    this.replying.set(true);
    this.error.set(null);

    try {
      const posted = await this.communication.reply(this.announcementId(), body);

      this.replies.update((items) => [...items, posted]);
      this.replyForm.reset({ body: '' });
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.replying.set(false);
    }
  }

  protected async send(thread: Thread, field: HTMLTextAreaElement): Promise<void> {
    const body = field.value.trim();

    if (body.length === 0 || this.answering() !== null) {
      return;
    }

    this.answering.set(thread.studentUserId);
    this.error.set(null);

    try {
      const answer = await this.communication.answer(
        this.announcementId(),
        thread.studentUserId,
        body,
      );

      this.replies.update((items) => [...items, answer]);
      field.value = '';
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.answering.set(null);
    }
  }

  protected mine(reply: AnnouncementReply): boolean {
    return this.auth.user()?.id === reply.authorUserId;
  }

  protected audience(announcement: Announcement): string {
    return announcement.schoolClassName ?? 'Цялото училище';
  }
}
