import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

@Component({
  selector: 'app-delete-button',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      class="ep-icon-button is-danger is-delete"
      type="button"
      [class.is-small]="small()"
      [disabled]="disabled()"
      [attr.aria-label]="label()"
      [title]="label()"
      (click)="press.emit()"
    >
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M4 7h16" />
        <path d="M10 11v6" />
        <path d="M14 11v6" />
        <path d="M6 7l1 12a2 2 0 002 2h6a2 2 0 002-2l1-12" />
        <path d="M9 7V5a2 2 0 012-2h2a2 2 0 012 2v2" />
      </svg>
    </button>
  `,
  styles: `
    :host {
      display: inline-flex;
    }

    .is-delete {
      color: var(--ep-fail);
      border-color: var(--ep-line);
    }

    .is-delete:disabled {
      cursor: not-allowed;
      opacity: 0.45;
    }

    .is-small {
      width: 28px;
      height: 28px;
    }

    .is-small svg {
      width: 15px;
      height: 15px;
    }
  `,
})
export class DeleteButtonComponent {
  readonly label = input('Изтриване');
  readonly disabled = input(false);
  readonly small = input(false);

  readonly press = output<void>();
}
