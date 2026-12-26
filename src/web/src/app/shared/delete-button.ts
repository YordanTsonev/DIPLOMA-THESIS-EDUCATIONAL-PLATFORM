import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  input,
  output,
  viewChild,
} from '@angular/core';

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
      (click)="ask()"
    >
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M4 7h16" />
        <path d="M10 11v6" />
        <path d="M14 11v6" />
        <path d="M6 7l1 12a2 2 0 002 2h6a2 2 0 002-2l1-12" />
        <path d="M9 7V5a2 2 0 012-2h2a2 2 0 012 2v2" />
      </svg>
    </button>

    <dialog #box class="ask">
      <p class="ask-title">Сигурни ли сте?</p>
      <p class="ask-body">Сигурни ли сте, че искате да изтриете {{ what() }}?</p>
      @if (note()) {
        <p class="ask-note">{{ note() }}</p>
      }
      <p class="ask-buttons">
        <button class="ep-button ep-button-secondary" type="button" (click)="close()">Отказ</button>
        <button class="ep-button ep-button-danger" type="button" (click)="confirm()">Изтриване</button>
      </p>
    </dialog>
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

    .ask {
      max-width: 380px;
      padding: 22px 24px;
      color: var(--ep-text);
      text-align: left;
      background: var(--ep-surface);
      border: 1px solid var(--ep-line);
      border-radius: var(--ep-radius);
      box-shadow: 0 18px 44px rgb(0 0 0 / 28%);
    }

    .ask::backdrop {
      background: rgb(0 0 0 / 45%);
    }

    .ask-title {
      margin: 0;
      font-family: var(--ep-serif);
      font-size: 1.15rem;
      color: var(--ep-text);
    }

    .ask-body {
      margin: 10px 0 0;
      line-height: 1.5;
    }

    .ask-note {
      margin: 8px 0 0;
      font-size: 0.85rem;
      color: var(--ep-muted);
    }

    .ask-buttons {
      display: flex;
      gap: 10px;
      justify-content: flex-end;
      margin: 20px 0 0;
    }
  `,
})
export class DeleteButtonComponent {
  readonly label = input('Изтриване');
  readonly what = input('това');
  readonly note = input('');
  readonly disabled = input(false);
  readonly small = input(false);

  readonly press = output<void>();

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('box');

  protected ask(): void {
    this.dialog().nativeElement.showModal();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected confirm(): void {
    this.close();
    this.press.emit();
  }
}
