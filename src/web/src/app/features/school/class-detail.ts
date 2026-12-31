import { RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { User, UserRole } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';
import { describeError } from '../../core/auth/problem-details';
import { SchoolService } from '../../core/school/school.service';
import {
  ClassStudent,
  SchoolClass,
  SubjectItem,
  TeachingAssignment,
} from '../../core/school/school.models';

@Component({
  selector: 'app-school-class-detail',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, DatePipe, RouterLink],
  styleUrl: './class-detail.scss',
  templateUrl: './class-detail.html',
})
export class SchoolClassDetailComponent implements OnInit {
  private readonly school = inject(SchoolService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly classId = input.required<string>();

  protected readonly isAdmin = computed(() => this.auth.role() === UserRole.Admin);

  protected readonly schoolClass = signal<SchoolClass | null>(null);
  protected readonly students = signal<ClassStudent[]>([]);
  protected readonly assignments = signal<TeachingAssignment[]>([]);
  protected readonly availableStudents = signal<User[]>([]);
  protected readonly teachers = signal<User[]>([]);
  protected readonly subjects = signal<SubjectItem[]>([]);

  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly enrollForm = this.formBuilder.nonNullable.group({
    studentUserId: ['', Validators.required],
  });

  protected readonly assignForm = this.formBuilder.nonNullable.group({
    subjectId: ['', Validators.required],
    teacherUserId: ['', Validators.required],
    weeklyHours: [4, [Validators.required, Validators.min(1), Validators.max(40)]],
  });

  protected readonly homeroomForm = this.formBuilder.nonNullable.group({
    teacherUserId: [''],
  });

  async ngOnInit(): Promise<void> {
    this.loading.set(true);
    try {
      const all = await this.school.classes();
      const current = all.find((item) => item.id === this.classId()) ?? null;

      if (!current) {
        this.error.set('Този клас не е намерен.');
        return;
      }

      this.schoolClass.set(current);
      this.homeroomForm.reset({ teacherUserId: current.homeroomTeacherId ?? '' });

      await this.loadDetail();

      if (this.isAdmin()) {
        const [teachers, subjects] = await Promise.all([
          this.school.usersByRole(UserRole.Teacher),
          this.school.subjects(),
        ]);

        this.teachers.set(teachers);
        this.subjects.set(subjects);
      }
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  private async loadDetail(): Promise<void> {
    const [students, assignments] = await Promise.all([
      this.school.classStudents(this.classId()),
      this.school.assignments(this.classId()),
    ]);

    this.students.set(students);
    this.assignments.set(assignments);

    if (this.isAdmin()) {
      const allStudents = await this.school.usersByRole(UserRole.Student);
      const enrolled = new Set(students.map((student) => student.studentUserId));
      this.availableStudents.set(allStudents.filter((student) => !enrolled.has(student.id)));
    }
  }

  protected async setHomeroomTeacher(): Promise<void> {
    this.error.set(null);

    try {
      const teacherUserId = this.homeroomForm.getRawValue().teacherUserId;
      const updated = await this.school.assignHomeroomTeacher(
        this.classId(),
        teacherUserId || null,
      );

      this.schoolClass.set(updated);
      this.notice.set('Класният ръководител е записан.');
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected async enroll(): Promise<void> {
    if (this.enrollForm.invalid) {
      this.enrollForm.markAllAsTouched();
      return;
    }

    this.error.set(null);
    this.notice.set(null);

    try {
      await this.school.enrollStudent(this.classId(), this.enrollForm.getRawValue().studentUserId);
      this.enrollForm.reset();
      this.notice.set('Ученикът е записан.');
      await this.loadDetail();
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected async assignSubject(): Promise<void> {
    if (this.assignForm.invalid) {
      this.assignForm.markAllAsTouched();
      return;
    }

    this.error.set(null);
    this.notice.set(null);

    try {
      const { subjectId, teacherUserId, weeklyHours } = this.assignForm.getRawValue();
      await this.school.createAssignment(teacherUserId, subjectId, this.classId(), weeklyHours);
      this.assignForm.reset({ weeklyHours: 4 });
      this.notice.set('Предметът е добавен към класа.');
      await this.loadDetail();
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected openStudent(student: ClassStudent): void {
    if (!this.isAdmin()) {
      return;
    }

    void this.router.navigate([
      '/admin/classes',
      this.classId(),
      'students',
      student.studentUserId,
    ]);
  }

  protected async withdraw(student: ClassStudent): Promise<void> {
    this.error.set(null);

    try {
      await this.school.withdrawStudent(this.classId(), student.studentUserId);
      await this.loadDetail();
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected async back(): Promise<void> {
    await this.router.navigate(['..'], { relativeTo: this.route });
  }
}
