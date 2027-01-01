import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { describeError } from '../../core/auth/problem-details';
import {
  GRADE_KIND_LABELS,
  GRADE_REASON_LABELS,
  GradebookService,
  SubjectPerformance,
} from '../../core/gradebook/gradebook.service';
import { AbsenceListComponent } from '../../shared/absence-list';

@Component({
  selector: 'app-subject-grades',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe, AbsenceListComponent],
  styleUrl: './subject-grades.scss',
  templateUrl: './subject-grades.html',
})
export class SubjectGradesComponent implements OnInit {
  private readonly gradebook = inject(GradebookService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly assignmentId = input.required<string>();

  protected readonly reasonLabels = GRADE_REASON_LABELS;
  protected readonly kindLabels = GRADE_KIND_LABELS;

  protected readonly subject = signal<SubjectPerformance | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    this.loading.set(true);

    try {
      const report = await this.gradebook.myReport();
      const match = report.subjects.find(
        (item) => item.teachingAssignmentId === this.assignmentId(),
      );

      if (match === undefined) {
        this.error.set('Този предмет не е намерен.');
      } else {
        this.subject.set(match);
      }
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected band(value: number): string {
    if (value >= 4.5) {
      return 'pass';
    }

    return value >= 3 ? 'mid' : 'low';
  }

  protected async back(): Promise<void> {
    await this.router.navigate(['..'], { relativeTo: this.route });
  }
}
