import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import {
  AssessmentService,
  Attempt,
  QUESTION_KIND_LABELS,
} from '../../core/assessment/assessment.service';
import { describeError } from '../../core/auth/problem-details';

@Component({
  selector: 'app-exam-attempt',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, DecimalPipe],
  styleUrl: './exams.scss',
  templateUrl: './exam-attempt.html',
})
export class ExamAttemptComponent implements OnInit {
  private readonly assessment = inject(AssessmentService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly examId = input.required<string>();
  readonly attemptId = input.required<string>();

  protected readonly kindLabels = QUESTION_KIND_LABELS;

  protected readonly attempt = signal<Attempt | null>(null);

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly reviewForm = this.formBuilder.nonNullable.group({
    questionId: [''],
    points: [0, Validators.required],
    feedback: ['', Validators.maxLength(1000)],
  });

  protected readonly noteForm = this.formBuilder.nonNullable.group({
    feedback: ['', Validators.maxLength(1000)],
  });

  protected readonly releaseForm = this.formBuilder.nonNullable.group({
    attemptId: [''],
    mark: [0, [Validators.required, Validators.min(2), Validators.max(6)]],
  });

  async ngOnInit(): Promise<void> {
    try {
      const all = await this.assessment.attempts(this.examId());
      const current =
        all.map((row) => row.attempt).find((item) => item?.id === this.attemptId()) ?? null;

      if (!current) {
        this.error.set('Това явяване не е намерено.');
        return;
      }

      this.attempt.set(current);
      this.noteForm.setValue({ feedback: current.feedback ?? '' });
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  private flash(message: string): void {
    this.notice.set(message);
    setTimeout(() => {
      if (this.notice() === message) {
        this.notice.set(null);
      }
    }, 4000);
  }

  protected startReview(questionId: string, points: number | null, feedback: string | null): void {
    this.reviewForm.setValue({ questionId, points: points ?? 0, feedback: feedback ?? '' });
  }

  protected async review(): Promise<void> {
    const { questionId, points, feedback } = this.reviewForm.getRawValue();

    if (questionId === '' || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);

    try {
      const updated = await this.assessment.review(
        this.attemptId(),
        questionId,
        points,
        feedback.trim() || null,
      );

      this.attempt.set(updated);
      this.reviewForm.reset({ questionId: '', points: 0, feedback: '' });
      this.flash('Отговорът е оценен.');
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async comment(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);

    try {
      const { feedback } = this.noteForm.getRawValue();
      const saved = await this.assessment.comment(this.attemptId(), feedback.trim() || null);

      this.attempt.set(saved);
      this.flash(saved.feedback ? 'Бележката е изпратена на ученика.' : 'Бележката е премахната.');
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected startRelease(attempt: Attempt): void {
    this.releaseForm.setValue({
      attemptId: attempt.id,
      mark: attempt.mark ?? attempt.suggestedMark,
    });
  }

  protected async release(): Promise<void> {
    const { attemptId, mark } = this.releaseForm.getRawValue();

    if (attemptId !== this.attemptId() || this.releaseForm.invalid || this.busy()) {
      this.releaseForm.markAllAsTouched();
      return;
    }

    this.busy.set(true);
    this.error.set(null);

    try {
      const released = await this.assessment.release(this.attemptId(), mark);

      this.attempt.set(released);
      this.releaseForm.reset({ attemptId: '', mark: 0 });
      this.flash(`Резултатът е публикуван с оценка ${released.mark}.`);
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async back(): Promise<void> {
    await this.router.navigate(['../..'], { relativeTo: this.route });
  }
}
