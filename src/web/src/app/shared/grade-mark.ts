import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

@Component({
  selector: 'app-grade-mark',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe],
  template: `
    <span class="holder">
      <span class="ep-mark" [attr.data-band]="band()" [title]="reason()">
        {{ value() | number: '1.0-2' }}
      </span>
      @if (givenAt()) {
        <span class="when">{{ givenAt() | date: 'dd.MM.yy' }}</span>
      }
    </span>
  `,
  styles: `
    .holder {
      display: inline-flex;
      flex-direction: column;
      align-items: center;
      gap: 2px;
    }
    .when {
      font-size: 0.68rem;
      line-height: 1;
      color: var(--ep-muted);
      white-space: nowrap;
    }
  `,
})
export class GradeMarkComponent {
  readonly value = input.required<number>();
  readonly givenAt = input<string | null>(null);
  readonly reason = input('');

  protected readonly band = computed(() => {
    const value = this.value();

    if (value >= 4.5) {
      return 'pass';
    }

    return value >= 3 ? 'mid' : 'low';
  });
}
