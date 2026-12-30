import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { GradeMarkComponent } from '../../shared/grade-mark';
import { GradeNoteComponent } from '../../shared/grade-note';
import { Router } from '@angular/router';
import { describeError } from '../../core/auth/problem-details';
import {
  Grade,
  GradebookService,
  StudentReport,
  SubjectPerformance,
} from '../../core/gradebook/gradebook.service';

@Component({
  selector: 'app-my-grades',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [GradeMarkComponent, GradeNoteComponent, DecimalPipe],
  styleUrl: './my-grades.scss',
  templateUrl: './my-grades.html',
})
export class MyGradesComponent implements OnInit {
  private readonly gradebook = inject(GradebookService);
  private readonly router = inject(Router);

  protected readonly report = signal<StudentReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly picked = signal<Grade | null>(null);

  async ngOnInit(): Promise<void> {
    this.loading.set(true);

    try {
      this.report.set(await this.gradebook.myReport());
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected show(grade: Grade, event: Event): void {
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

  protected band(value: number): string {
    if (value >= 4.5) {
      return 'pass';
    }

    return value >= 3 ? 'mid' : 'low';
  }

  protected async open(subject: SubjectPerformance): Promise<void> {
    await this.router.navigate(['/student', 'grades', subject.teachingAssignmentId]);
  }
}
