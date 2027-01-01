import { DeleteButtonComponent } from '../../shared/delete-button';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import {
  AssessmentService,
  Attempt,
  Exam,
  ExamRosterRow,
  QUESTION_KINDS,
  QUESTION_KIND_LABELS,
} from '../../core/assessment/assessment.service';
import { describeError } from '../../core/auth/problem-details';

@Component({
  selector: 'app-exam-detail',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, DatePipe, DecimalPipe, DeleteButtonComponent],
  styleUrl: './exams.scss',
  templateUrl: './exam-detail.html',
})
export class ExamDetailComponent implements OnInit {
  private readonly assessment = inject(AssessmentService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly examId = input.required<string>();

  protected readonly kindLabels = QUESTION_KIND_LABELS;
  protected readonly kinds = QUESTION_KINDS;

  protected readonly exam = signal<Exam | null>(null);
  protected readonly attempts = signal<readonly ExamRosterRow[]>([]);

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly questionForm = this.formBuilder.nonNullable.group({
    kind: ['SingleChoice', Validators.required],
    text: ['', [Validators.required, Validators.maxLength(2000)]],
    explanation: ['', Validators.maxLength(1000)],
    points: [1, [Validators.required, Validators.min(1), Validators.max(100)]],
  });

  protected readonly options = signal<readonly { text: string; isCorrect: boolean }[]>([
    { text: '', isCorrect: false },
    { text: '', isCorrect: false },
  ]);

  async ngOnInit(): Promise<void> {
    await this.reload();
  }

  private async reload(): Promise<void> {
    try {
      const full = await this.assessment.exam(this.examId());
      this.exam.set(full);
      this.attempts.set(full.isPublished ? await this.assessment.attempts(full.id) : []);
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected band(value: number): string {
    if (value >= 4.5) {
      return 'pass';
    }

    return value >= 3 ? 'mid' : 'low';
  }

  private flash(message: string): void {
    this.notice.set(message);
    setTimeout(() => {
      if (this.notice() === message) {
        this.notice.set(null);
      }
    }, 4000);
  }

  protected get isOpenKind(): boolean {
    return this.questionForm.getRawValue().kind === 'OpenText';
  }

  protected addOption(): void {
    this.options.set([...this.options(), { text: '', isCorrect: false }]);
  }

  protected removeOption(index: number): void {
    this.options.set(this.options().filter((_, position) => position !== index));
  }

  protected setOptionText(index: number, event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.options.set(
      this.options().map((option, position) =>
        position === index ? { ...option, text: value } : option,
      ),
    );
  }

  protected toggleCorrect(index: number): void {
    const single = this.questionForm.getRawValue().kind === 'SingleChoice';

    this.options.set(
      this.options().map((option, position) => {
        if (position === index) {
          return { ...option, isCorrect: !option.isCorrect };
        }

        return single ? { ...option, isCorrect: false } : option;
      }),
    );
  }

  protected async addQuestion(): Promise<void> {
    if (this.questionForm.invalid || this.busy()) {
      this.questionForm.markAllAsTouched();
      return;
    }

    const value = this.questionForm.getRawValue();
    const payloadOptions = this.isOpenKind
      ? []
      : this.options()
          .filter((option) => option.text.trim() !== '')
          .map((option) => ({ text: option.text.trim(), isCorrect: option.isCorrect }));

    await this.run(async () => {
      await this.assessment.addQuestion(this.examId(), {
        kind: value.kind,
        text: value.text,
        explanation: value.explanation.trim() || null,
        options: payloadOptions,
        points: value.points,
      });

      this.questionForm.patchValue({ text: '', explanation: '' });
      this.options.set([
        { text: '', isCorrect: false },
        { text: '', isCorrect: false },
      ]);
      this.flash('Въпросът е добавен.');
    });
  }

  protected async removeItem(questionId: string): Promise<void> {
    await this.run(async () => {
      await this.assessment.removeItem(this.examId(), questionId);
    });
  }

  protected readonly closesOn = signal('');

  protected async publish(): Promise<void> {
    const chosen = this.closesOn();
    const closesAt = chosen === '' ? null : new Date(`${chosen}T23:59:59`).toISOString();

    await this.run(async () => {
      await this.assessment.publish(this.examId(), null, closesAt);
      this.flash('Тестът е публикуван и вече е видим за учениците.');
    });
  }

  protected setClosesOn(value: string): void {
    this.closesOn.set(value);
  }

  protected async toggleVariant(which: 'questions' | 'options'): Promise<void> {
    const exam = this.exam();

    if (exam === null || exam.isPublished) {
      return;
    }

    await this.run(async () => {
      this.exam.set(
        await this.assessment.setVariants(
          exam.id,
          which === 'questions' ? !exam.shuffleQuestions : exam.shuffleQuestions,
          which === 'options' ? !exam.shuffleOptions : exam.shuffleOptions,
        ),
      );
    });
  }

  protected async removeExam(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);

    try {
      await this.assessment.deleteExam(this.examId());
      await this.back();
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected readonly gradingId = signal<string | null>(null);

  protected readonly absenteeForm = this.formBuilder.nonNullable.group({
    mark: [2, [Validators.required, Validators.min(2), Validators.max(6)]],
  });

  protected startGrading(row: ExamRosterRow): void {
    this.gradingId.set(row.studentUserId);
    this.absenteeForm.setValue({ mark: 2 });
  }

  protected async gradeAbsentee(row: ExamRosterRow): Promise<void> {
    const exam = this.exam();

    if (exam === null || this.absenteeForm.invalid || this.busy()) {
      return;
    }

    await this.run(async () => {
      await this.assessment.gradeAbsentee(
        exam.id,
        row.studentUserId,
        Number(this.absenteeForm.getRawValue().mark),
      );

      this.gradingId.set(null);
      this.notice.set(`Оценката на ${row.studentName} е нанесена.`);
    });
  }

  protected async showAttempt(attempt: Attempt): Promise<void> {
    await this.router.navigate(['attempts', attempt.id], { relativeTo: this.route });
  }

  protected async back(): Promise<void> {
    await this.router.navigate(['..'], { relativeTo: this.route });
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);

    try {
      await action();
      await this.reload();
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }
}
