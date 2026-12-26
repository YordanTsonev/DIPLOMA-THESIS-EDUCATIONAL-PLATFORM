import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { describeError } from '../../core/auth/problem-details';
import { SchoolService } from '../../core/school/school.service';
import { PERIODS, ScheduleSlot, TeachingAssignment, WEEKDAYS } from '../../core/school/school.models';
import { DeleteButtonComponent } from '../../shared/delete-button';

interface Tally {
  readonly subjectName: string;
  readonly teacherName: string;
  readonly placed: number;
  readonly wanted: number;
}

@Component({
  selector: 'app-class-schedule',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, DeleteButtonComponent],
  styleUrl: './class-schedule.scss',
  templateUrl: './class-schedule.html',
})
export class ClassScheduleComponent implements OnInit {
  private readonly school = inject(SchoolService);

  readonly classId = input.required<string>();

  protected readonly days = WEEKDAYS;
  protected readonly periods = PERIODS;

  protected readonly slots = signal<readonly ScheduleSlot[]>([]);
  protected readonly assignments = signal<readonly TeachingAssignment[]>([]);
  protected readonly loading = signal(false);
  protected readonly filling = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly dragging = signal<ScheduleSlot | null>(null);

  protected readonly className = computed(() => this.assignments()[0]?.schoolClassName ?? '');

  protected readonly tallies = computed<readonly Tally[]>(() =>
    this.assignments().map((assignment) => ({
      subjectName: assignment.subjectName,
      teacherName: assignment.teacherName,
      placed: this.slots().filter((slot) => slot.teachingAssignmentId === assignment.id).length,
      wanted: assignment.weeklyHours,
    })),
  );

  protected readonly missing = computed(() =>
    this.tallies().reduce((total, tally) => total + Math.max(0, tally.wanted - tally.placed), 0),
  );

  async ngOnInit(): Promise<void> {
    this.loading.set(true);
    try {
      const [slots, assignments] = await Promise.all([
        this.school.classSchedule(this.classId()),
        this.school.assignments(this.classId()),
      ]);
      this.slots.set(slots);
      this.assignments.set(assignments);
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.loading.set(false);
    }
  }

  protected at(day: string, period: number): ScheduleSlot | undefined {
    return this.slots().find((slot) => slot.dayOfWeek === day && slot.period === period);
  }

  protected time(period: number): string {
    const slot = this.slots().find((item) => item.period === period);
    return slot ? `${slot.startsAt.slice(0, 5)} – ${slot.endsAt.slice(0, 5)}` : '';
  }

  protected async fill(): Promise<void> {
    this.filling.set(true);
    this.error.set(null);
    try {
      this.slots.set(await this.school.fillSchedule(this.classId()));
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.filling.set(false);
    }
  }

  protected async drop(day: string, period: number): Promise<void> {
    const slot = this.dragging();
    this.dragging.set(null);

    if (!slot || (slot.dayOfWeek === day && slot.period === period)) {
      return;
    }

    this.error.set(null);
    try {
      this.slots.set(await this.school.moveScheduleSlot(slot.id, day, period));
    } catch (failure) {
      this.error.set(describeError(failure));
    }
  }

  protected async remove(slot: ScheduleSlot): Promise<void> {
    this.error.set(null);
    try {
      await this.school.removeScheduleSlot(slot.id);
      this.slots.update((items) => items.filter((item) => item.id !== slot.id));
    } catch (failure) {
      this.error.set(describeError(failure));
    }
  }
}
