import { ConfirmButtonComponent } from '../../shared/confirm-button';
import { DatePipe, DecimalPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { describeError } from '../../core/auth/problem-details';
import { Router } from '@angular/router';
import { HomeworkService, StudentAssignment } from '../../core/homework/homework.service';

@Component({
  selector: 'app-my-homework',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ConfirmButtonComponent, ReactiveFormsModule, DatePipe, DecimalPipe],
  styleUrl: './my-homework.scss',
  templateUrl: './my-homework.html',
})
export class MyHomeworkComponent implements OnInit {
  private readonly homework = inject(HomeworkService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);

  protected readonly assignments = signal<readonly StudentAssignment[]>([]);
  protected readonly selected = signal<StudentAssignment | null>(null);
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly pending = computed(
    () => this.assignments().filter((item) => item.submission === null && !item.isOverdue).length,
  );

  protected readonly chosenFile = signal<File | null>(null);

  protected readonly submitForm = this.formBuilder.nonNullable.group({
    text: ['', Validators.maxLength(8000)],
  });

  protected readonly subjectFilter = signal<string | null>(null);

  protected readonly subjectNames = computed(() =>
    [...new Set(this.assignments().map((item) => item.subjectName))].sort((a, b) => a.localeCompare(b)),
  );

  protected readonly visibleAssignments = computed(() => {
    const subject = this.subjectFilter();
    return subject === null
      ? this.assignments()
      : this.assignments().filter((item) => item.subjectName === subject);
  });

  async ngOnInit(): Promise<void> {
    this.loading.set(true);

    try {
      this.assignments.set(await this.homework.mine());
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected async toExam(item: StudentAssignment): Promise<void> {
    if (item.examId) {
      await this.router.navigate(['/student/exams', item.examId]);
    }
  }

  protected async toExamResult(item: StudentAssignment): Promise<void> {
    if (item.examId) {
      await this.router.navigate(['/student/exams', item.examId, 'result']);
    }
  }

  protected statusClass(item: StudentAssignment): string {
    const label = this.status(item);

    if (label === 'проверено') {
      return 'is-ok';
    }

    if (label === 'просрочено') {
      return 'is-bad';
    }

    return label.startsWith('предадено') ? 'is-wait' : '';
  }

  protected band(mark: number | null): string {
    if (mark === null) {
      return 'low';
    }

    if (mark >= 4.5) {
      return 'pass';
    }

    return mark >= 3 ? 'mid' : 'low';
  }

  protected status(item: StudentAssignment): string {
    if (item.examId) {
      if (item.examReleased) {
        return 'проверено';
      }

      return item.examSubmitted ? 'предадено' : item.isOverdue ? 'просрочено' : 'предстои';
    }

    if (item.submission?.reviewedAt) {
      return 'проверено';
    }

    if (item.submission) {
      return item.submission.isLate ? 'предадено със закъснение' : 'предадено';
    }

    return item.isOverdue ? 'просрочено' : 'предстои';
  }

  protected back(): void {
    this.selected.set(null);
  }

  private flash(message: string): void {
    this.notice.set(message);
    setTimeout(() => {
      if (this.notice() === message) {
        this.notice.set(null);
      }
    }, 4000);
  }

  protected open(item: StudentAssignment): void {
    const current = this.selected();
    this.notice.set(null);
    this.error.set(null);

    if (current?.id === item.id) {
      this.selected.set(null);
      return;
    }

    this.selected.set(item);
    this.chosenFile.set(null);
    this.submitForm.setValue({ text: item.submission?.text ?? '' });
  }

  protected pick(event: Event): void {
    this.chosenFile.set((event.target as HTMLInputElement).files?.[0] ?? null);
  }

  protected async downloadAssignment(item: StudentAssignment): Promise<void> {
    this.error.set(null);

    try {
      await this.homework.downloadAssignmentFile(item);
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected async downloadOwn(submission: { id: string; fileName: string | null }): Promise<void> {
    this.error.set(null);

    try {
      await this.homework.downloadSubmissionFile(submission);
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected async withdraw(item: StudentAssignment): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);

    try {
      await this.homework.withdraw(item.id);
      this.chosenFile.set(null);
      this.submitForm.setValue({ text: '' });
      this.assignments.set(await this.homework.mine());
      this.selected.set(this.assignments().find((entry) => entry.id === item.id) ?? null);
      this.flash('Предаването е отменено.');
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async submit(): Promise<void> {
    const item = this.selected();

    if (!item || this.submitForm.invalid || this.busy()) {
      this.submitForm.markAllAsTouched();
      return;
    }

    const text = this.submitForm.getRawValue().text.trim();

    if (text === '' && !this.chosenFile() && !item.submission?.fileName) {
      this.error.set('Напишете отговор или прикачете файл.');
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);

    try {
      await this.homework.submit(item.id, text, this.chosenFile());
      this.chosenFile.set(null);
      this.assignments.set(await this.homework.mine());
      this.selected.set(this.assignments().find((entry) => entry.id === item.id) ?? null);
      this.flash('Домашното е предадено.');
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }
}
