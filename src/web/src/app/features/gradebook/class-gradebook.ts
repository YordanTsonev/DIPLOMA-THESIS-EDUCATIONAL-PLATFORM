import { DeleteButtonComponent } from '../../shared/delete-button';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { AbsenceListComponent } from '../../shared/absence-list';
import { GradeMarkComponent } from '../../shared/grade-mark';
import { GradeNoteComponent } from '../../shared/grade-note';
import { ActivatedRoute } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { describeError } from '../../core/auth/problem-details';
import {
  ABSENCE_KINDS,
  ClassGradebook,
  GRADE_KIND_LABELS,
  GRADE_KINDS,
  GRADE_REASONS,
  Grade,
  GradebookService,
  REMARK_KINDS,
  Remark,
  StudentRow,
} from '../../core/gradebook/gradebook.service';
import { SchoolService } from '../../core/school/school.service';
import { ScheduleSlot, TeachingAssignment } from '../../core/school/school.models';

const DAYS = [
  'Sunday',
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
];

@Component({
  selector: 'app-class-gradebook',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    AbsenceListComponent,
    GradeMarkComponent,
    GradeNoteComponent,
    ReactiveFormsModule,
    DatePipe,
    DecimalPipe,
    DeleteButtonComponent,
  ],
  styleUrl: './class-gradebook.scss',
  templateUrl: './class-gradebook.html',
})
export class ClassGradebookComponent implements OnInit {
  private readonly gradebook = inject(GradebookService);
  private readonly school = inject(SchoolService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly reasons = GRADE_REASONS;
  protected readonly kinds = GRADE_KINDS;
  protected readonly kindLabels = GRADE_KIND_LABELS;
  protected readonly absenceKinds = ABSENCE_KINDS;
  protected readonly remarkKinds = REMARK_KINDS;
  protected readonly schedule = signal<readonly ScheduleSlot[]>([]);
  protected readonly absenceDate = signal(new Date().toISOString().slice(0, 10));

  protected readonly periods = computed(() => {
    const day = DAYS[new Date(`${this.absenceDate()}T00:00:00`).getDay()];

    return this.schedule()
      .filter((slot) => slot.teachingAssignmentId === this.selectedId() && slot.dayOfWeek === day)
      .map((slot) => slot.period)
      .sort((left, right) => left - right);
  });

  private readonly route = inject(ActivatedRoute);

  protected readonly assignments = signal<readonly TeachingAssignment[]>([]);
  protected readonly selectedId = signal<string>('');
  protected readonly view = signal<ClassGradebook | null>(null);
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly activeStudent = signal<StudentRow | null>(null);
  protected readonly picked = signal<Grade | null>(null);
  protected readonly remarks = signal<readonly Remark[]>([]);

  protected readonly gradeForm = this.formBuilder.nonNullable.group({
    value: [5, [Validators.required, Validators.min(2), Validators.max(6)]],
    kind: ['Current', Validators.required],
    reason: ['Oral', Validators.required],
    comment: [''],
  });

  protected readonly absenceForm = this.formBuilder.nonNullable.group({
    date: [new Date().toISOString().slice(0, 10), Validators.required],
    period: [1, Validators.required],
    kind: ['Unexcused', Validators.required],
    note: [''],
  });

  protected readonly remarkForm = this.formBuilder.nonNullable.group({
    kind: ['Warning', Validators.required],
    text: ['', [Validators.required, Validators.maxLength(600)]],
  });

  async ngOnInit(): Promise<void> {
    this.loading.set(true);
    try {
      const [assignments, schedule] = await Promise.all([
        this.school.assignments(),
        this.school.mySchedule(),
      ]);

      this.assignments.set(assignments);
      this.schedule.set(schedule);

      const wanted = this.route.snapshot.queryParamMap.get('assignment');
      const chosen = assignments.find((item) => item.id === wanted) ?? assignments[0];

      if (chosen) {
        await this.select(chosen.id);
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

  protected async select(teachingAssignmentId: string): Promise<void> {
    this.selectedId.set(teachingAssignmentId);
    this.activeStudent.set(null);
    this.syncPeriod();
    this.loading.set(true);
    this.error.set(null);

    try {
      this.view.set(await this.gradebook.classGradebook(teachingAssignmentId));
    } catch (error) {
      this.error.set(describeError(error));
      this.view.set(null);
    } finally {
      this.loading.set(false);
    }
  }

  protected closeStudent(): void {
    this.activeStudent.set(null);
  }

  private flash(message: string): void {
    this.notice.set(message);
    setTimeout(() => {
      if (this.notice() === message) {
        this.notice.set(null);
      }
    }, 4000);
  }

  protected show(grade: Grade, event: MouseEvent): void {
    event.stopPropagation();
    this.picked.set(this.picked()?.id === grade.id ? null : grade);
  }

  protected pickedIn(student: StudentRow): Grade | null {
    const grade = this.picked();
    return grade !== null && student.grades.some((item) => item.id === grade.id) ? grade : null;
  }

  protected chooseDate(event: Event): void {
    this.absenceDate.set((event.target as HTMLInputElement).value);
    this.syncPeriod();
  }

  protected syncPeriod(): void {
    const allowed = this.periods();
    const period = this.absenceForm.controls.period;

    if (!allowed.includes(period.getRawValue())) {
      period.setValue(allowed[0] ?? 0);
    }

    if (allowed.length === 0) {
      period.disable({ emitEvent: false });
    } else {
      period.enable({ emitEvent: false });
    }
  }

  protected openStudent(student: StudentRow): void {
    const same = this.activeStudent()?.studentUserId === student.studentUserId;

    this.activeStudent.set(same ? null : student);
    this.remarkForm.reset({ kind: 'Warning', text: '' });

    void this.loadRemarks();
  }

  protected async writeRemark(): Promise<void> {
    const student = this.activeStudent();

    if (!student || this.remarkForm.invalid || this.busy()) {
      this.remarkForm.markAllAsTouched();
      return;
    }

    await this.run(async () => {
      const { kind, text } = this.remarkForm.getRawValue();

      await this.gradebook.writeRemark({
        studentUserId: student.studentUserId,
        teachingAssignmentId: this.selectedId(),
        kind,
        text: text.trim(),
      });

      this.remarkForm.reset({ kind: 'Warning', text: '' });
      this.flash('Отзивът е записан.');
    });
  }

  protected async deleteRemark(remarkId: string): Promise<void> {
    await this.run(async () => {
      await this.gradebook.deleteRemark(remarkId);
      this.flash('Отзивът е премахнат.');
    });
  }

  private async loadRemarks(): Promise<void> {
    const student = this.activeStudent();

    if (!student || this.selectedId() === '') {
      this.remarks.set([]);
      return;
    }

    try {
      const all = await this.gradebook.classRemarks(this.selectedId());
      this.remarks.set(all.filter((item) => item.studentUserId === student.studentUserId));
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected async giveGrade(): Promise<void> {
    const student = this.activeStudent();

    if (!student || this.gradeForm.invalid || this.busy()) {
      this.gradeForm.markAllAsTouched();
      return;
    }

    await this.run(async () => {
      const { value, kind, reason, comment } = this.gradeForm.getRawValue();

      await this.gradebook.giveGrade({
        studentUserId: student.studentUserId,
        teachingAssignmentId: this.selectedId(),
        value,
        kind,
        reason: kind === 'Current' ? reason : 'Written',
        comment: comment.trim() || null,
      });

      this.gradeForm.reset({ value: 5, kind: 'Current', reason: 'Oral', comment: '' });
      this.flash('Оценката е нанесена.');
    });
  }

  protected async recordAbsence(): Promise<void> {
    const student = this.activeStudent();

    if (!student || this.absenceForm.invalid || this.busy()) {
      this.absenceForm.markAllAsTouched();
      return;
    }

    await this.run(async () => {
      const { date, period, kind, note } = this.absenceForm.getRawValue();

      await this.gradebook.recordAbsence({
        studentUserId: student.studentUserId,
        teachingAssignmentId: this.selectedId(),
        date,
        period,
        kind,
        note: note.trim() || null,
      });

      this.flash('Отсъствието е записано.');
    });
  }

  protected async deleteGrade(gradeId: string): Promise<void> {
    await this.run(async () => {
      await this.gradebook.deleteGrade(gradeId);
      this.flash('Оценката е премахната.');
    });
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);

    try {
      await action();
      const current = this.activeStudent()?.studentUserId;
      await this.select(this.selectedId());

      if (current) {
        const refreshed = this.view()?.students.find((item) => item.studentUserId === current);
        this.activeStudent.set(refreshed ?? null);
        await this.loadRemarks();
      }
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }
}
