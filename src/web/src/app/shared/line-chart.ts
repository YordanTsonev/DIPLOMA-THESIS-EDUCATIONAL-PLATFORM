import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';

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

interface Reading {
  readonly name: string;
  readonly colour: string;
  readonly text: string;
  readonly x: number;
  readonly y: number;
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
  protected readonly active = signal<number | null>(null);
  protected readonly byKeys = signal(false);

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

  protected readonly crosshair = computed(() => {
    const index = this.active();
    return index === null ? null : this.plotX(index);
  });

  protected readonly readings = computed<readonly Reading[]>(() => {
    const index = this.active();

    if (index === null) {
      return [];
    }

    return this.series()
      .map((entry) => ({ entry, value: entry.values[index] ?? null }))
      .filter((pair): pair is { entry: ChartSeries; value: number } => pair.value !== null)
      .map((pair) => ({
        name: pair.entry.name,
        colour: pair.entry.colour,
        text: this.format(pair.value),
        x: this.plotX(index),
        y: this.plotY(pair.value),
      }));
  });

  protected readonly tipLabel = computed(() => {
    const index = this.active();
    return index === null ? '' : (this.labels()[index] ?? '');
  });

  protected readonly tipLeft = computed(() => {
    const index = this.active();
    return index === null ? 0 : (this.plotX(index) / WIDTH) * 100;
  });

  protected readonly tipTop = computed(() => {
    const readings = this.readings();

    if (readings.length === 0) {
      return 0;
    }

    return (Math.min(...readings.map((reading) => reading.y)) / HEIGHT) * 100;
  });

  protected readonly tipFlipped = computed(() => this.tipLeft() > 58);

  protected readonly tipBelow = computed(() => this.tipTop() < 42);

  protected point(event: PointerEvent | MouseEvent): void {
    const target = event.currentTarget as SVGGraphicsElement | null;
    const count = this.labels().length;

    if (target === null || count === 0) {
      return;
    }

    this.byKeys.set(false);
    const box = target.getBoundingClientRect();

    if (box.width === 0) {
      return;
    }

    const inside = ((event.clientX - box.left) / box.width) * WIDTH;
    const span = WIDTH - LEFT - RIGHT;
    const step = count < 2 ? span : span / (count - 1);
    const index = Math.round((inside - LEFT) / step);

    this.active.set(Math.min(Math.max(index, 0), count - 1));
  }

  protected step(event: KeyboardEvent): void {
    this.byKeys.set(true);
    const count = this.labels().length;

    if (count === 0) {
      return;
    }

    if (event.key === 'Escape') {
      this.active.set(null);
      return;
    }

    const move = event.key === 'ArrowLeft' ? -1 : event.key === 'ArrowRight' ? 1 : 0;

    if (move === 0) {
      return;
    }

    event.preventDefault();
    const now = this.active() ?? (move > 0 ? -1 : count);
    this.active.set(Math.min(Math.max(now + move, 0), count - 1));
  }

  protected clear(): void {
    this.active.set(null);
  }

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
