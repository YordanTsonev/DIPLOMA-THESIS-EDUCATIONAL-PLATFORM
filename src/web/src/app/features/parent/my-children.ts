import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { AbsenceListComponent } from '../../shared/absence-list';
import { GradeMarkComponent } from '../../shared/grade-mark';
import { GradeNoteComponent } from '../../shared/grade-note';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { describeError } from '../../core/auth/problem-details';
import {
  GRADE_REASON_LABELS,
  Grade,
  StudentReport,
  SubjectPerformance,
} from '../../core/gradebook/gradebook.service';
import { StudentAssignment } from '../../core/homework/homework.service';
import { Child, GuardiansService } from '../../core/school/guardians.service';

@Component({
  selector: 'app-my-children',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AbsenceListComponent, GradeMarkComponent, GradeNoteComponent, RouterLink, DatePipe, DecimalPipe],
  styleUrl: './my-children.scss',
  templateUrl: './my-children.html',
})
export class MyChildrenComponent implements OnInit {
  private readonly guardians = inject(GuardiansService);
  private readonly http = inject(HttpClient);

  protected readonly reasonLabels = GRADE_REASON_LABELS;

  protected readonly children = signal<readonly Child[]>([]);
  protected readonly selected = signal<Child | null>(null);
  protected readonly report = signal<StudentReport | null>(null);
  protected readonly picked = signal<Grade | null>(null);
  protected readonly homework = signal<readonly StudentAssignment[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    this.loading.set(true);

    try {
      const children = await this.guardians.myChildren();
      this.children.set(children);

      if (children.length > 0) {
        await this.select(children[0]);
      }
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected async select(child: Child): Promise<void> {
    this.selected.set(child);
    this.error.set(null);
    this.loading.set(true);

    try {
      const [report, homework] = await Promise.all([
        firstValueFrom(
          this.http.get<StudentReport>(`/api/v1/gradebook/students/${child.studentUserId}`),
        ),
        firstValueFrom(
          this.http.get<StudentAssignment[]>(`/api/v1/homework/students/${child.studentUserId}`),
        ),
      ]);

      this.report.set(report);
      this.homework.set(homework);
    } catch (error) {
      this.error.set(describeError(error));
      this.report.set(null);
      this.homework.set([]);
    } finally {
      this.loading.set(false);
    }
  }

  protected show(grade: Grade, event: MouseEvent): void {
    event.stopPropagation();
    this.picked.set(this.picked()?.id === grade.id ? null : grade);
  }

  protected readonly openAbsences = signal<string | null>(null);

  protected toggleAbsences(subject: SubjectPerformance): void {
    const id = subject.teachingAssignmentId;
    this.openAbsences.set(this.openAbsences() === id ? null : id);
  }

  protected pickedIn(grades: readonly Grade[]): Grade | null {
    const grade = this.picked();
    return grade !== null && grades.some((item) => item.id === grade.id) ? grade : null;
  }

  protected band(value: number): string {
    if (value >= 4.5) {
      return 'pass';
    }

    return value >= 3 ? 'mid' : 'low';
  }

  protected status(item: StudentAssignment): string {
    if (item.submission?.reviewedAt) {
      return 'проверено';
    }

    if (item.submission) {
      return 'предадено';
    }

    return item.isOverdue ? 'просрочено' : 'предстои';
  }
}
