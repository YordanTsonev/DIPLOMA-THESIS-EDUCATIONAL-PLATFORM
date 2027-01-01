import { HttpClient } from '@angular/common/http';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { AssessmentService, Exam, StudentExam } from '../../core/assessment/assessment.service';
import {
  GRADE_REASON_LABELS,
  Grade,
  GradebookService,
  StudentReport,
} from '../../core/gradebook/gradebook.service';
import {
  HomeworkAssignment,
  HomeworkService,
  StudentAssignment,
} from '../../core/homework/homework.service';
import { Child, GuardiansService } from '../../core/school/guardians.service';
import { CountComponent } from '../../shared/count';
import { SchoolService } from '../../core/school/school.service';
import { HealthReport, SystemService } from '../../core/system.service';
import { PagedResult } from '../../core/auth/auth.models';
import { firstValueFrom } from 'rxjs';
import { TeachingAssignment } from '../../core/school/school.models';

interface ChildRow {
  readonly child: Child;
  readonly average: number | null;
  readonly unexcused: number;
  readonly due: number;
}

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
  imports: [DatePipe, DecimalPipe, RouterLink, CountComponent],
  styleUrl: './dashboard.scss',
  templateUrl: './dashboard.html',
})
export class DashboardComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly homework = inject(HomeworkService);
  private readonly assessment = inject(AssessmentService);
  private readonly gradebook = inject(GradebookService);
  private readonly school = inject(SchoolService);
  private readonly guardians = inject(GuardiansService);
  private readonly system = inject(SystemService);
  private readonly http = inject(HttpClient);

  readonly audience = input.required<'student' | 'teacher' | 'parent' | 'admin'>();

  protected readonly user = this.auth.user;
  protected readonly loading = signal(false);
  protected readonly report = signal<StudentReport | null>(null);

  private readonly assignments = signal<readonly StudentAssignment[]>([]);
  private readonly exams = signal<readonly StudentExam[]>([]);

  protected readonly lessons = signal<readonly TeachingAssignment[]>([]);
  protected readonly teacherHomework = signal<readonly HomeworkAssignment[]>([]);
  protected readonly teacherExams = signal<readonly Exam[]>([]);

  protected readonly greeting = computed(() => {
    const current = this.user();
    return current === null ? 'Добре дошли' : `Добре дошъл, ${current.firstName}`;
  });

  protected readonly today = new Date();

  protected readonly isStudent = computed(() => this.audience() === 'student');

  protected readonly isTeacher = computed(() => this.audience() === 'teacher');

  protected readonly isParent = computed(() => this.audience() === 'parent');

  protected readonly isAdmin = computed(() => this.audience() === 'admin');

  protected readonly childRows = signal<readonly ChildRow[]>([]);

  protected readonly childrenDue = computed(() =>
    this.childRows().reduce((total, row) => total + row.due, 0),
  );

  protected readonly childrenUnexcused = computed(() =>
    this.childRows().reduce((total, row) => total + row.unexcused, 0),
  );

  protected readonly userCount = signal<number | null>(null);
  protected readonly classCount = signal<number | null>(null);
  protected readonly subjectCount = signal<number | null>(null);
  protected readonly health = signal<HealthReport | null>(null);

  protected readonly healthy = computed(() => this.health()?.status === 'Healthy');

  protected readonly healthRows = computed(() => Object.entries(this.health()?.entries ?? {}));

  protected readonly toReview = computed(() => {
    const homework = this.teacherHomework()
      .filter((item) => !item.examId && item.submissionCount > item.reviewedCount)
      .map((item) => ({
        key: `hw-${item.id}`,
        title: item.title,
        meta: `${item.subjectName} · ${item.schoolClassName}`,
        count: item.submissionCount - item.reviewedCount,
        unit: 'предадени',
        route: '/teacher/homework',
      }));

    const exams = this.teacherExams()
      .filter((exam) => exam.awaitingReview > 0)
      .map((exam) => ({
        key: `exam-${exam.id}`,
        title: exam.title,
        meta: `${exam.subjectName} · ${exam.schoolClassName}`,
        count: exam.awaitingReview,
        unit: 'за проверка',
        route: '/teacher/exams',
      }));

    return [...exams, ...homework];
  });

  protected readonly pendingTotal = computed(() =>
    this.toReview().reduce((total, item) => total + item.count, 0),
  );

  protected readonly overdueHomework = computed(() =>
    this.teacherHomework().filter((item) => item.isOverdue && item.submissionCount < item.studentCount),
  );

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

  protected readonly openExams = computed(
    () => this.exams().filter((exam) => exam.isOpen && !exam.isSubmitted).length,
  );

  protected readonly dueHomework = computed(
    () => this.assignments().filter((item) => item.submission === null).length,
  );

  protected readonly overallAverage = computed(() => this.report()?.overallAverage ?? null);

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
    if (this.isTeacher()) {
      await this.loadTeacher();
      return;
    }

    if (this.isParent()) {
      await this.loadParent();
      return;
    }

    if (this.isAdmin()) {
      await this.loadAdmin();
      return;
    }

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

  private async loadTeacher(): Promise<void> {
    this.loading.set(true);

    const [lessons, homework, exams] = await Promise.all([
      this.school.assignments().catch(() => []),
      this.homework.assignments().catch(() => []),
      this.assessment.exams().catch(() => []),
    ]);

    this.lessons.set(lessons);
    this.teacherHomework.set(homework);
    this.teacherExams.set(exams);
    this.loading.set(false);
  }

  private async loadParent(): Promise<void> {
    this.loading.set(true);

    const children = await this.guardians.myChildren().catch(() => []);

    const rows = await Promise.all(
      children.map(async (child) => {
        const [report, homework] = await Promise.all([
          firstValueFrom(
            this.http.get<StudentReport>(`/api/v1/gradebook/students/${child.studentUserId}`),
          ).catch(() => null),
          firstValueFrom(
            this.http.get<readonly StudentAssignment[]>(
              `/api/v1/homework/students/${child.studentUserId}`,
            ),
          ).catch(() => [] as readonly StudentAssignment[]),
        ]);

        return {
          child,
          average: report?.overallAverage ?? null,
          unexcused: (report?.subjects ?? []).reduce(
            (total, subject) => total + subject.unexcusedAbsences,
            0,
          ),
          due: homework.filter((item) => item.submission === null).length,
        };
      }),
    );

    this.childRows.set(rows);
    this.loading.set(false);
  }

  private async loadAdmin(): Promise<void> {
    this.loading.set(true);

    const [users, classes, subjects, health] = await Promise.all([
      firstValueFrom(
        this.http.get<PagedResult<unknown>>('/api/v1/users', { params: { pageSize: 1 } }),
      ).catch(() => null),
      this.school.classes().catch(() => []),
      this.school.subjects().catch(() => []),
      this.system.getHealth().catch(() => null),
    ]);

    this.userCount.set(users?.totalCount ?? null);
    this.classCount.set(classes.length);
    this.subjectCount.set(subjects.length);
    this.health.set(health);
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
