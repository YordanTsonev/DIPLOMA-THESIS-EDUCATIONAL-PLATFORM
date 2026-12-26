import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export interface ChartSeries {
  readonly name: string;
  readonly colour: string;
  readonly values: readonly (number | null)[];
}

interface DrawnSeries {
  readonly name: string;
  readonly colour: string;
  readonly path: string;
  readonly dots: readonly { readonly x: number; readonly y: number }[];
}

const WIDTH = 640;
const HEIGHT = 240;
const LEFT = 8;
const RIGHT = 48;
const TOP = 14;
const BOTTOM = 30;

@Component({
  selector: 'ep-line-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './line-chart.scss',
  templateUrl: './line-chart.html',
})
export class LineChartComponent {
  readonly labels = input.required<readonly string[]>();
  readonly series = input.required<readonly ChartSeries[]>();
  readonly decimals = input(2);
  readonly caption = input('');

  protected readonly width = WIDTH;
  protected readonly height = HEIGHT;

  private readonly bounds = computed(() => {
    const numbers = this.series()
      .flatMap((entry) => entry.values)
      .filter((value): value is number => value !== null);

    if (numbers.length === 0) {
      return { low: 0, high: 1 };
    }

    const low = Math.min(...numbers);
    const high = Math.max(...numbers);
    const pad = (high - low || Math.abs(high) || 1) * 0.15;

    return { low: low - pad, high: high + pad };
  });

  protected readonly ticks = computed(() => {
    const { low, high } = this.bounds();

    return [0, 1, 2, 3].map((step) => {
      const value = high - ((high - low) / 3) * step;
      return { y: this.plotY(value), text: this.format(value) };
    });
  });

  protected readonly marks = computed(() => {
    const labels = this.labels();
    const every = Math.max(1, Math.ceil(labels.length / 6));

    return labels
      .map((text, index) => ({ text, x: this.plotX(index), index }))
      .filter((mark) => mark.index % every === 0);
  });

  protected readonly drawn = computed<readonly DrawnSeries[]>(() =>
    this.series().map((entry) => {
      const dots = entry.values
        .map((value, index) => ({ value, index }))
        .filter((point): point is { value: number; index: number } => point.value !== null)
        .map((point) => ({ x: this.plotX(point.index), y: this.plotY(point.value) }));

      return {
        name: entry.name,
        colour: entry.colour,
        dots,
        path: dots.map((dot, index) => `${index === 0 ? 'M' : 'L'}${dot.x} ${dot.y}`).join(' '),
      };
    }),
  );

  protected readonly isEmpty = computed(() => this.drawn().every((entry) => entry.dots.length === 0));

  private plotX(index: number): number {
    const count = this.labels().length;
    const span = WIDTH - LEFT - RIGHT;

    return count < 2 ? LEFT + span / 2 : LEFT + (span / (count - 1)) * index;
  }

  private plotY(value: number): number {
    const { low, high } = this.bounds();
    const span = HEIGHT - TOP - BOTTOM;

    return high === low ? TOP + span / 2 : TOP + span - ((value - low) / (high - low)) * span;
  }

  private format(value: number): string {
    return new Intl.NumberFormat('bg-BG', {
      minimumFractionDigits: this.decimals(),
      maximumFractionDigits: this.decimals(),
    }).format(value);
  }
}
