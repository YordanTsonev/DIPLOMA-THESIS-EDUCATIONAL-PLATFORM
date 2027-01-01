import { DeleteButtonComponent } from '../../shared/delete-button';
import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { describeError } from '../../core/auth/problem-details';
import {
  HomeworkAssignment,
  HomeworkService,
  HomeworkRosterRow,
  Submission,
} from '../../core/homework/homework.service';
import { AssessmentService, Exam } from '../../core/assessment/assessment.service';
import { SchoolService } from '../../core/school/school.service';
import { TeachingAssignment } from '../../core/school/school.models';

@Component({
  selector: 'app-teacher-homework',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, DatePipe, DecimalPipe, NgTemplateOutlet, DeleteButtonComponent],
  styleUrl: './teacher-homework.scss',
  templateUrl: './teacher-homework.html',
})
export class TeacherHomeworkComponent implements OnInit {
  private readonly homework = inject(HomeworkService);
  private readonly school = inject(SchoolService);
  private readonly assessment = inject(AssessmentService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly subjects = signal<readonly TeachingAssignment[]>([]);
  protected readonly assignments = signal<readonly HomeworkAssignment[]>([]);
  protected readonly selected = signal<HomeworkAssignment | null>(null);
  protected readonly submissions = signal<readonly HomeworkRosterRow[]>([]);

  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly formOpen = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly chosenFile = signal<File | null>(null);
  protected readonly publishedExams = signal<readonly Exam[]>([]);

  protected readonly createForm = this.formBuilder.nonNullable.group({
    teachingAssignmentId: ['', Validators.required],
    title: ['', [Validators.required, Validators.maxLength(160)]],
    description: ['', Validators.maxLength(4000)],
    dueOn: ['', Validators.required],
    isGraded: [true],
    examId: [''],
  });

  protected readonly reviewForm = this.formBuilder.nonNullable.group({
    studentUserId: [''],
    mark: [''],
    feedback: ['', Validators.maxLength(1000)],
  });

  private readonly route = inject(ActivatedRoute);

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
      const [subjects, assignments, exams] = await Promise.all([
        this.school.assignments(),
        this.homework.assignments(),
        this.assessment.exams(),
      ]);

      this.subjects.set(subjects);
      this.assignments.set(assignments);

      const wanted = this.route.snapshot.queryParamMap.get('subject');

      if (wanted !== null && this.subjectNames().includes(wanted)) {
        this.subjectFilter.set(wanted);
      }
      this.publishedExams.set(exams.filter((exam) => exam.isPublished));

      if (subjects.length > 0) {
        this.createForm.patchValue({ teachingAssignmentId: subjects[0].id });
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

  protected examsFor(teachingAssignmentId: string): readonly Exam[] {
    return this.publishedExams().filter(
      (exam) => exam.teachingAssignmentId === teachingAssignmentId,
    );
  }

  protected pick(event: Event): void {
    this.chosenFile.set((event.target as HTMLInputElement).files?.[0] ?? null);
  }

  protected async downloadAssignment(assignment: HomeworkAssignment): Promise<void> {
    this.error.set(null);

    try {
      await this.homework.downloadAssignmentFile(assignment);
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected async downloadSubmission(submission: Submission): Promise<void> {
    this.error.set(null);

    try {
      await this.homework.downloadSubmissionFile(submission);
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected async create(): Promise<void> {
    if (this.createForm.invalid || this.busy()) {
      this.createForm.markAllAsTouched();
      return;
    }

    await this.run(async () => {
      const value = this.createForm.getRawValue();

      await this.homework.create(
        {
          teachingAssignmentId: value.teachingAssignmentId,
          title: value.title,
          description: value.description.trim() || null,
          dueOn: value.dueOn,
          isGraded: value.examId ? false : value.isGraded,
          examId: value.examId || null,
        },
        this.chosenFile(),
      );

      this.createForm.patchValue({ title: '', description: '', examId: '' });
      this.chosenFile.set(null);
      this.formOpen.set(false);
      this.flash('Домашното е зададено.');
    });
  }

  protected band(value: number): string {
    if (value >= 4.5) {
      return 'pass';
    }

    return value >= 3 ? 'mid' : 'low';
  }

  protected back(): void {
    this.selected.set(null);
    this.submissions.set([]);
  }

  private flash(message: string): void {
    this.notice.set(message);
    setTimeout(() => {
      if (this.notice() === message) {
        this.notice.set(null);
      }
    }, 4000);
  }

  protected async open(assignment: HomeworkAssignment): Promise<void> {
    if (this.selected()?.id === assignment.id) {
      this.selected.set(null);
      this.submissions.set([]);
      return;
    }

    this.selected.set(assignment);
    this.error.set(null);

    try {
      this.submissions.set(await this.homework.submissions(assignment.id));
    } catch (error) {
      this.error.set(describeError(error));
      this.submissions.set([]);
    }
  }

  protected handedIn(row: HomeworkRosterRow): boolean {
    return row.submission !== null && row.submission.origin !== 'Teacher';
  }

  protected startReview(row: HomeworkRosterRow): void {
    this.reviewForm.setValue({
      studentUserId: row.studentUserId,
      mark: row.submission?.mark == null ? '' : `${row.submission.mark}`,
      feedback: row.submission?.feedback ?? '',
    });
  }

  protected async review(): Promise<void> {
    const { studentUserId, mark, feedback } = this.reviewForm.getRawValue();
    const assignment = this.selected();

    if (studentUserId === '' || assignment === null || this.busy()) {
      return;
    }

    await this.run(async () => {
      const given = `${mark ?? ''}`.trim();

      await this.homework.review(
        assignment.id,
        studentUserId,
        given === '' ? null : Number(given),
        feedback.trim() || null,
      );
      this.reviewForm.reset({ studentUserId: '', mark: '', feedback: '' });
      this.flash(given === '' ? 'Коментарът е изпратен на ученика.' : 'Проверката е записана.');
    });
  }

  protected async remove(assignment: HomeworkAssignment): Promise<void> {
    await this.run(async () => {
      await this.homework.remove(assignment.id);
      this.selected.set(null);
      this.submissions.set([]);
      this.flash('Домашното е премахнато.');
    });
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);

    try {
      await action();
      this.assignments.set(await this.homework.assignments());

      const current = this.selected();
      if (current) {
        const refreshed = this.assignments().find((item) => item.id === current.id) ?? null;
        this.selected.set(refreshed);
        this.submissions.set(refreshed ? await this.homework.submissions(refreshed.id) : []);
      }
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }
}
