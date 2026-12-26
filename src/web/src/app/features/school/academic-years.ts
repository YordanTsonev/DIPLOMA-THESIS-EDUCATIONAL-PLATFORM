import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { describeError } from '../../core/auth/problem-details';
import { AcademicYear } from '../../core/school/school.models';
import { SchoolService } from '../../core/school/school.service';

@Component({
  selector: 'app-school-academic-years',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, DatePipe],
  styleUrl: './academic-years.scss',
  templateUrl: './academic-years.html',
})
export class SchoolAcademicYearsComponent implements OnInit {
  private readonly school = inject(SchoolService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly years = signal<AcademicYear[]>([]);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly editing = signal<string | null>(null);

  protected readonly termForm = this.formBuilder.nonNullable.group({
    firstTermEndsOn: ['', Validators.required],
    secondTermStartsOn: ['', Validators.required],
  });

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);

    try {
      this.years.set(await this.school.academicYears());
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected edit(year: AcademicYear): void {
    this.error.set(null);
    this.notice.set(null);
    this.editing.set(year.id);
    this.termForm.setValue({
      firstTermEndsOn: year.firstTermEndsOn ?? '',
      secondTermStartsOn: year.secondTermStartsOn ?? '',
    });
  }

  protected cancel(): void {
    this.editing.set(null);
    this.termForm.reset();
  }

  protected async save(year: AcademicYear): Promise<void> {
    if (this.termForm.invalid) {
      this.termForm.markAllAsTouched();
      return;
    }

    this.error.set(null);
    this.notice.set(null);

    const { firstTermEndsOn, secondTermStartsOn } = this.termForm.getRawValue();

    if (secondTermStartsOn <= firstTermEndsOn) {
      this.error.set('Вторият срок трябва да започва след края на първия.');
      return;
    }

    if (firstTermEndsOn <= year.startsOn || secondTermStartsOn >= year.endsOn) {
      this.error.set('Сроковете трябва да са в рамките на учебната година.');
      return;
    }

    try {
      await this.school.setTerms(year.id, firstTermEndsOn, secondTermStartsOn);
      this.notice.set(`Сроковете на ${year.name} са записани.`);
      this.editing.set(null);
      this.termForm.reset();
      await this.load();
    } catch (error) {
      this.error.set(describeError(error));
    }
  }
}
