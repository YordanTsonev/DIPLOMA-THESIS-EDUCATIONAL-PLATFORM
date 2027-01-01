import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

@Component({
  selector: 'app-grade-mark',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe],
  template: `
    <button
      class="ep-mark"
      type="button"
      [attr.data-band]="band()"
      [class.is-open]="open()"
      [attr.aria-expanded]="open()"
      (click)="pick.emit($event)"
    >
      {{ value() | number: '1.0-2' }}
    </button>
  `,
  styles: `
    :host { display: inline-flex; }
    .ep-mark {
      font: inherit;
      cursor: pointer;
      border: 1px solid transparent;
    }
    .ep-mark:hover { filter: brightness(1.12); }
    .ep-mark.is-open { border-color: var(--ep-ink); }
  `,
})
export class GradeMarkComponent {
  readonly value = input.required<number>();
  readonly open = input(false);

  readonly pick = output<MouseEvent>();

  protected readonly band = computed(() => {
    const value = this.value();

    if (value >= 4.5) {
      return 'pass';
    }

    return value >= 3 ? 'mid' : 'low';
  });
}
