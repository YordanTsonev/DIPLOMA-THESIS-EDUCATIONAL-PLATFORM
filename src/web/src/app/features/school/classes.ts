import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { UserRole } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';
import { describeError } from '../../core/auth/problem-details';
import { SchoolService } from '../../core/school/school.service';
import { AcademicYear, SchoolClass } from '../../core/school/school.models';

@Component({
  selector: 'app-school-classes',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule],
  styleUrl: './classes.scss',
  templateUrl: './classes.html',
})
export class SchoolClassesComponent implements OnInit {
  private readonly school = inject(SchoolService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly isAdmin = computed(() => this.auth.role() === UserRole.Admin);

  protected readonly years = signal<AcademicYear[]>([]);
  protected readonly classes = signal<SchoolClass[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly filter = this.formBuilder.nonNullable.group({
    academicYearId: [''],
  });

  protected readonly createForm = this.formBuilder.nonNullable.group({
    grade: [9, [Validators.required, Validators.min(1), Validators.max(12)]],
    section: ['', [Validators.required, Validators.maxLength(4)]],
  });

  async ngOnInit(): Promise<void> {
    this.loading.set(true);
    try {
      const years = await this.school.academicYears();
      this.years.set(years);

      const current = years.find((year) => year.isCurrent) ?? years.at(0);
      if (current) {
        this.filter.patchValue({ academicYearId: current.id });
      }

      await this.loadClasses();
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected async loadClasses(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const yearId = this.filter.getRawValue().academicYearId;
      this.classes.set(await this.school.classes(yearId || undefined));
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected async open(schoolClass: SchoolClass): Promise<void> {
    await this.router.navigate([schoolClass.id], { relativeTo: this.route });
  }

  protected async createClass(): Promise<void> {
    const yearId = this.filter.getRawValue().academicYearId;

    if (this.createForm.invalid || !yearId) {
      this.createForm.markAllAsTouched();
      return;
    }

    this.error.set(null);
    try {
      const { grade, section } = this.createForm.getRawValue();
      await this.school.createClass(yearId, grade, section, null);
      this.createForm.patchValue({ section: '' });
      await this.loadClasses();
    } catch (error) {
      this.error.set(describeError(error));
    }
  }
}
