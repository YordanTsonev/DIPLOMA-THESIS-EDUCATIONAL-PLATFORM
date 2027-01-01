import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { GRADE_KIND_LABELS, GRADE_REASON_LABELS, Grade } from '../core/gradebook/gradebook.service';

@Component({
  selector: 'app-grade-note',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe],
  template: `
    <div class="note">
      <p class="line">
        Оценка <strong>{{ word() }} ({{ grade().value | number: '1.0-2' }})</strong> по
        <strong>{{ grade().subjectName }}</strong> на
        <strong>{{ grade().givenAt | date: 'dd.MM.yyyy' }}</strong>
      </p>
      <p class="line small">
        Вид: <em>{{ reason() }}</em>
        @if (kind() !== 'Текуща') {
          · {{ kind() }}
        }
        @if (grade().comment) {
          · {{ grade().comment }}
        }
      </p>
    </div>
  `,
  styles: `
    .note {
      padding: 10px 14px;
      text-align: left;
      background: var(--ep-brass-wash);
      border-left: 3px solid var(--ep-brass);
      border-radius: 0 var(--ep-radius-control) var(--ep-radius-control) 0;
    }
    .line { margin: 0; font-size: 0.875rem; line-height: 1.5; color: var(--ep-text); }
    .small { margin-top: 2px; font-size: 0.8125rem; color: var(--ep-muted); }
  `,
})
export class GradeNoteComponent {
  readonly grade = input.required<Grade>();

  protected readonly reason = computed(
    () => GRADE_REASON_LABELS[this.grade().reason] ?? this.grade().reason,
  );

  protected readonly kind = computed(
    () => GRADE_KIND_LABELS[this.grade().kind] ?? this.grade().kind,
  );

  protected readonly word = computed(() => {
    const rounded = Math.round(this.grade().value);
    const words: Record<number, string> = {
      2: 'Слаб',
      3: 'Среден',
      4: 'Добър',
      5: 'Много добър',
      6: 'Отличен',
    };

    return words[rounded] ?? '';
  });
}
