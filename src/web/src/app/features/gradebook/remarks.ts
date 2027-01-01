import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { describeError } from '../../core/auth/problem-details';
import {
  GradebookService,
  StudentRemarks,
  SubjectRemarks,
} from '../../core/gradebook/gradebook.service';

@Component({
  selector: 'app-remarks',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe],
  styleUrl: './remarks.scss',
  templateUrl: './remarks.html',
})
export class RemarksComponent implements OnInit {
  private readonly gradebook = inject(GradebookService);

  readonly studentUserId = input('');

  protected readonly view = signal<StudentRemarks | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly opened = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    this.loading.set(true);

    try {
      const id = this.studentUserId();

      this.view.set(id ? await this.gradebook.studentRemarks(id) : await this.gradebook.myRemarks());
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected toggle(subject: SubjectRemarks): void {
    if (subject.remarks.length === 0) {
      return;
    }

    this.opened.set(this.opened() === subject.teachingAssignmentId ? null : subject.teachingAssignmentId);
  }

  protected total(kind: 'warnings' | 'praises'): number {
    const subjects = this.view()?.subjects ?? [];

    return subjects.reduce((sum, subject) => sum + subject[kind], 0);
  }
}
