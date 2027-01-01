import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Absence, absenceLabel, excuseLabel } from '../core/gradebook/gradebook.service';

@Component({
  selector: 'app-absence-list',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe],
  template: `
    @if (absences().length === 0) {
      <p class="ep-muted empty">Няма отсъствия.</p>
    } @else {
      <ul class="absence-list">
        @for (absence of absences(); track absence.id) {
          <li>
            <span class="when">{{ absence.date | date: 'shortDate' }} · {{ absence.period }} час</span>
            @if (withSubject()) {
              <span class="ep-muted">{{ absence.subjectName }}</span>
            }
            <span
              class="ep-chip is-small"
              [class.is-ok]="absence.kind === 'Excused'"
              [class.is-bad]="absence.kind === 'Unexcused'"
              [class.is-wait]="absence.kind === 'Late'"
              >{{ label(absence.kind) }}</span
            >
            @if (absence.kind === 'Excused') {
              <span class="why">{{ reasonOf(absence.excusedFor) }}</span>
              @if (absence.excusedAt) {
                <span class="ep-muted">извинено на {{ absence.excusedAt | date: 'shortDate' }}</span>
              }
            }
            @if (absence.note) {
              <span class="ep-muted">{{ absence.note }}</span>
            }
          </li>
        }
      </ul>
    }
  `,
  styles: `
    .empty {
      margin: 0;
      font-size: 0.9375rem;
    }

    .absence-list {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: 8px;
      width: 100%;
    }

    .absence-list li {
      display: flex;
      align-items: center;
      gap: 10px;
      flex-wrap: wrap;
      padding: 9px 12px;
      border: 1px solid var(--ep-line);
      border-left: 3px solid var(--ep-line);
      border-radius: var(--ep-radius-control);
      background: var(--ep-surface-alt);
      font-size: 0.9375rem;
    }

    .when {
      font-variant-numeric: tabular-nums;
      font-weight: 600;
    }

    .why {
      color: var(--ep-brass-text);
      font-weight: 600;
    }
  `,
})
export class AbsenceListComponent {
  readonly absences = input.required<readonly Absence[]>();
  readonly withSubject = input(false);

  protected readonly label = absenceLabel;
  protected readonly reasonOf = excuseLabel;
}
