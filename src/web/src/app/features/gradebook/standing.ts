import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { describeError } from '../../core/auth/problem-details';
import { AuthService } from '../../core/auth/auth.service';
import { GradebookService, StudentStanding, TrendPoint } from '../../core/gradebook/gradebook.service';
import { ChartSeries, LineChartComponent } from '../../shared/line-chart';
import { CountComponent } from '../../shared/count';

const RANGES = [
  { months: 1, label: '1м' },
  { months: 3, label: '3м' },
  { months: 6, label: '6м' },
  { months: 12, label: '1г' },
] as const;

@Component({
  selector: 'app-standing',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LineChartComponent, CountComponent],
  styleUrl: './standing.scss',
  templateUrl: './standing.html',
})
export class StandingComponent implements OnInit {
  private readonly gradebook = inject(GradebookService);
  private readonly auth = inject(AuthService);

  protected readonly ranges = RANGES;
  protected readonly months = signal(3);
  protected readonly data = signal<StudentStanding | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly labels = computed(() =>
    (this.data()?.averageTrend ?? []).map((point) => this.weekLabel(point.week)),
  );

  protected readonly averageSeries = computed(() => this.toSeries(this.data()?.averageTrend ?? []));

  protected readonly countSeries = computed(() => this.toSeries(this.data()?.countTrend ?? []));

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async pick(months: number): Promise<void> {
    if (months === this.months()) {
      return;
    }

    this.months.set(months);
    await this.load();
  }

  private async load(): Promise<void> {
    const userId = this.auth.user()?.id;

    if (userId === undefined) {
      return;
    }

    this.loading.set(true);
    this.error.set(null);

    try {
      this.data.set(await this.gradebook.standing(userId, this.months()));
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  private toSeries(trend: readonly TrendPoint[]): ChartSeries[] {
    return [
      {
        name: 'Моят успех',
        colour: 'var(--ep-brass)',
        values: trend.map((point) => point.student),
      },
      {
        name: 'Паралелката',
        colour: 'var(--ep-accent)',
        values: trend.map((point) => point.classAverage),
      },
      {
        name: 'Училището',
        colour: 'var(--ep-muted)',
        values: trend.map((point) => point.schoolAverage),
      },
    ];
  }

  private weekLabel(week: string): string {
    return new Date(week).toLocaleDateString('bg-BG', { day: 'numeric', month: 'short' });
  }
}
