import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { AssessmentService, StudentExam } from '../../core/assessment/assessment.service';
import {
  GRADE_REASON_LABELS,
  Grade,
  GradebookService,
  StudentReport,
} from '../../core/gradebook/gradebook.service';
import { HomeworkService, StudentAssignment } from '../../core/homework/homework.service';

interface Upcoming {
  readonly key: string;
  readonly when: string;
  readonly title: string;
  readonly meta: string;
  readonly state: 'due' | 'done' | 'open';
  readonly badge: string | null;
  readonly route: string | null;
}

@Component({
  selector: 'app-dashboard',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe, RouterLink],
  styleUrl: './dashboard.scss',
  templateUrl: './dashboard.html',
})
export class DashboardComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly homework = inject(HomeworkService);
  private readonly assessment = inject(AssessmentService);
  private readonly gradebook = inject(GradebookService);

  readonly audience = input.required<'student' | 'teacher' | 'parent' | 'admin'>();

  protected readonly user = this.auth.user;
  protected readonly loading = signal(false);
  protected readonly report = signal<StudentReport | null>(null);

  private readonly assignments = signal<readonly StudentAssignment[]>([]);
  private readonly exams = signal<readonly StudentExam[]>([]);

  protected readonly greeting = computed(() => {
    const current = this.user();
    return current === null ? 'Добре дошли' : `Добре дошъл, ${current.firstName}`;
  });

  protected readonly today = new Date();

  protected readonly isStudent = computed(() => this.audience() === 'student');

  protected readonly upcoming = computed<readonly Upcoming[]>(() => {
    const fromExams = this.exams()
      .filter((exam) => exam.isOpen && !exam.isSubmitted)
      .map((exam) => ({
        key: `exam-${exam.examId}`,
        when: 'отворен сега',
        title: exam.title,
        meta: `${exam.subjectName} · ${exam.durationMinutes} минути · ${exam.questionCount} въпроса`,
        state: 'due' as const,
        badge: null,
        route: `/student/exams/${exam.examId}`,
      }));

    const fromHomework = this.assignments()
      .filter((item) => item.submission === null && !item.isOverdue)
      .map((item) => ({
        key: `hw-${item.id}`,
        when: `до ${this.shortDate(item.dueOn)}`,
        title: item.title,
        meta: `${item.subjectName} · домашна работа`,
        state: 'open' as const,
        badge: 'непредадено',
        route: '/student/homework',
      }));

    return [...fromExams, ...fromHomework].slice(0, 3);
  });

  protected readonly recentGrades = computed<readonly Grade[]>(() => {
    const subjects = this.report()?.subjects ?? [];
    return [...subjects.flatMap((subject) => subject.grades)]
      .sort((left, right) => right.givenAt.localeCompare(left.givenAt))
      .slice(0, 3);
  });

  protected readonly absenceSummary = computed(() => {
    const subjects = this.report()?.subjects ?? [];
    const unexcused = subjects.reduce((total, subject) => total + subject.unexcusedAbsences, 0);
    const late = subjects.reduce((total, subject) => total + subject.lateArrivals, 0);
    return { unexcused, late };
  });

  async ngOnInit(): Promise<void> {
    if (!this.isStudent()) {
      return;
    }

    this.loading.set(true);

    const [assignments, exams, report] = await Promise.all([
      this.homework.mine().catch(() => []),
      this.assessment.mine().catch(() => []),
      this.gradebook.myReport().catch(() => null),
    ]);

    this.assignments.set(assignments);
    this.exams.set(exams);
    this.report.set(report);
    this.loading.set(false);
  }

  protected reasonLabel(reason: string): string {
    return GRADE_REASON_LABELS[reason] ?? reason;
  }

  protected share(average: number | null): number {
    return average === null ? 0 : Math.round(((average - 2) / 4) * 100);
  }

  protected band(value: number): string {
    if (value >= 4.5) {
      return 'pass';
    }

    return value >= 3 ? 'mid' : 'low';
  }

  private shortDate(value: string): string {
    const parsed = new Date(value);
    return `${parsed.getDate()}.${`${parsed.getMonth() + 1}`.padStart(2, '0')}`;
  }
}
