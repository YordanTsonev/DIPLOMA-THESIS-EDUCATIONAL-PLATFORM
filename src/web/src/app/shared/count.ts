import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  signal,
} from '@angular/core';

@Component({
  selector: 'ep-count',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '{{ shown() }}',
})
export class CountComponent {
  private readonly destroyRef = inject(DestroyRef);

  readonly value = input.required<number | null>();
  readonly decimals = input(0);
  readonly duration = input(900);

  private readonly current = signal(0);
  private frame = 0;

  protected readonly shown = computed(() => {
    if (this.value() === null) {
      return '—';
    }

    return new Intl.NumberFormat('bg-BG', {
      minimumFractionDigits: this.decimals(),
      maximumFractionDigits: this.decimals(),
    }).format(this.current());
  });

  constructor() {
    this.destroyRef.onDestroy(() => cancelAnimationFrame(this.frame));

    effect(() => {
      const target = this.value();

      if (target === null) {
        return;
      }

      cancelAnimationFrame(this.frame);

      if (this.skip()) {
        this.current.set(target);
        return;
      }

      const started = performance.now();
      const span = this.duration();

      const step = (now: number): void => {
        const share = Math.min((now - started) / span, 1);
        this.current.set(target * (1 - Math.pow(1 - share, 3)));

        if (share < 1) {
          this.frame = requestAnimationFrame(step);
        }
      };

      this.frame = requestAnimationFrame(step);
    });
  }

  private skip(): boolean {
    return (
      typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches
    );
  }
}
