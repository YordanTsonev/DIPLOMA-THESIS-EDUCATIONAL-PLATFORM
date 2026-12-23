import { DecimalPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';
import { AssessmentService, StudentExam } from '../../core/assessment/assessment.service';
import { describeError } from '../../core/auth/problem-details';

@Component({
  selector: 'app-my-exams',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe],
  styleUrl: './my-exams.scss',
  templateUrl: './my-exams.html',
})
export class MyExamsComponent implements OnInit {
  private readonly assessment = inject(AssessmentService);
  private readonly router = inject(Router);

  protected readonly exams = signal<readonly StudentExam[]>([]);
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly subjectFilter = signal<string | null>(null);

  protected readonly subjectNames = computed(() =>
    [...new Set(this.exams().map((exam) => exam.subjectName))].sort((a, b) => a.localeCompare(b)),
  );

  protected readonly visibleExams = computed(() => {
    const subject = this.subjectFilter();
    return subject === null ? this.exams() : this.exams().filter((exam) => exam.subjectName === subject);
  });

  async ngOnInit(): Promise<void> {
    this.loading.set(true);

    try {
      this.exams.set(await this.assessment.mine());
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected statusClass(exam: StudentExam): string {
    if (exam.isReleased) {
      return 'is-ok';
    }

    if (exam.isSubmitted) {
      return 'is-wait';
    }

    return exam.isOpen ? 'is-wait' : '';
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

  protected status(exam: StudentExam): string {
    if (exam.isReleased) {
      return 'оценен';
    }

    if (exam.isSubmitted) {
      return 'предаден';
    }

    if (exam.attemptId) {
      return 'започнат';
    }

    return exam.isOpen ? 'отворен' : 'затворен';
  }

  protected async review(exam: StudentExam): Promise<void> {
    await this.router.navigate(['/student/exams', exam.examId, 'result']);
  }

  protected async enter(exam: StudentExam): Promise<void> {
    if (exam.isSubmitted || this.busy()) {
      return;
    }

    if (!exam.isOpen) {
      this.error.set('Този тест не е отворен в момента.');
      return;
    }

    this.busy.set(true);
    this.error.set(null);

    try {
      await this.assessment.start(exam.examId);
      await this.router.navigate(['/student/exams', exam.examId]);
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }
}
