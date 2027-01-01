import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AbsenceListComponent } from '../../shared/absence-list';
import { GradeMarkComponent } from '../../shared/grade-mark';
import { GradeNoteComponent } from '../../shared/grade-note';
import { describeError } from '../../core/auth/problem-details';
import {
  Grade,
  GradebookService,
  StudentReport,
  SubjectPerformance,
} from '../../core/gradebook/gradebook.service';

@Component({
  selector: 'app-student-record',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AbsenceListComponent, GradeMarkComponent, GradeNoteComponent, DecimalPipe],
  styleUrl: './student-record.scss',
  templateUrl: './student-record.html',
})
export class StudentRecordComponent implements OnInit {
  private readonly gradebook = inject(GradebookService);
  private readonly router = inject(Router);

  readonly classId = input.required<string>();
  readonly studentUserId = input.required<string>();

  protected readonly report = signal<StudentReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly picked = signal<Grade | null>(null);

  async ngOnInit(): Promise<void> {
    this.loading.set(true);

    try {
      this.report.set(await this.gradebook.studentReport(this.studentUserId()));
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected back(): void {
    void this.router.navigate(['/admin/classes', this.classId()]);
  }

  protected readonly openAbsences = signal<string | null>(null);

  protected toggleAbsences(subject: SubjectPerformance): void {
    const id = subject.teachingAssignmentId;
    this.openAbsences.set(this.openAbsences() === id ? null : id);
  }

  protected show(grade: Grade, event: MouseEvent): void {
    event.stopPropagation();
    this.picked.set(this.picked()?.id === grade.id ? null : grade);
  }

  protected pickedIn(subject: SubjectPerformance): Grade | null {
    const grade = this.picked();

    if (grade === null) {
      return null;
    }

    const all = [
      ...subject.terms.flatMap((term) => [...term.currentGrades, term.termGrade]),
      subject.annualGrade,
    ];

    return all.some((item) => item?.id === grade.id) ? grade : null;
  }

  protected totalAbsences(kind: 'unexcused' | 'excused' | 'late'): number {
    const subjects = this.report()?.subjects ?? [];

    return subjects.reduce((sum, subject) => {
      if (kind === 'unexcused') {
        return sum + subject.unexcusedAbsences;
      }

      return sum + (kind === 'excused' ? subject.excusedAbsences : subject.lateArrivals);
    }, 0);
  }
}
