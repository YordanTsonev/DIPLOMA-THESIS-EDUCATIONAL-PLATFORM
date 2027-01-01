import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { AssessmentService, Exam } from '../../core/assessment/assessment.service';
import { describeError } from '../../core/auth/problem-details';
import { SchoolService } from '../../core/school/school.service';
import { TeachingAssignment } from '../../core/school/school.models';

@Component({
  selector: 'app-exams',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule],
  styleUrl: './exams.scss',
  templateUrl: './exams.html',
})
export class ExamsComponent implements OnInit {
  private readonly assessment = inject(AssessmentService);
  private readonly school = inject(SchoolService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly assignments = signal<readonly TeachingAssignment[]>([]);
  protected readonly exams = signal<readonly Exam[]>([]);

  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    teachingAssignmentId: ['', Validators.required],
    title: ['', [Validators.required, Validators.maxLength(160)]],
    description: ['', Validators.maxLength(2000)],
    durationMinutes: [30, [Validators.required, Validators.min(5), Validators.max(240)]],
    shuffleQuestions: [true],
    shuffleOptions: [true],
  });

  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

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
      const [assignments, exams] = await Promise.all([
        this.school.assignments(),
        this.assessment.exams(),
      ]);

      this.assignments.set(assignments);
      this.exams.set(exams);

      const wanted = this.route.snapshot.queryParamMap.get('subject');

      if (wanted !== null && this.subjectNames().includes(wanted)) {
        this.subjectFilter.set(wanted);
      }

      if (assignments.length > 0) {
        this.createForm.patchValue({ teachingAssignmentId: assignments[0].id });
      }
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected toggleForm(): void {
    this.formOpen.set(!this.formOpen());
  }

  protected async create(): Promise<void> {
    if (this.createForm.invalid || this.busy()) {
      this.createForm.markAllAsTouched();
      return;
    }

    await this.run(async () => {
      const value = this.createForm.getRawValue();

      await this.assessment.createExam({
        teachingAssignmentId: value.teachingAssignmentId,
        title: value.title,
        description: value.description.trim() || null,
        durationMinutes: value.durationMinutes,
        shuffleQuestions: value.shuffleQuestions,
        shuffleOptions: value.shuffleOptions,
      });

      this.createForm.patchValue({ title: '', description: '' });
      this.formOpen.set(false);
      this.flash('Тестът е създаден. Сега добавете въпроси.');
    });
  }

  protected async open(exam: Exam): Promise<void> {
    await this.router.navigate([exam.id], { relativeTo: this.route });
  }

  private flash(message: string): void {
    this.notice.set(message);
    setTimeout(() => {
      if (this.notice() === message) {
        this.notice.set(null);
      }
    }, 4000);
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);

    try {
      await action();
      this.exams.set(await this.assessment.exams());
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }
}
