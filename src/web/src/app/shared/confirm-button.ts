import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  input,
  output,
  viewChild,
} from '@angular/core';

@Component({
  selector: 'app-confirm-button',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      class="ep-button"
      type="button"
      [class.ep-button-secondary]="tone() === 'quiet'"
      [disabled]="disabled()"
      (click)="open()"
    >
      {{ label() }}
    </button>

    <dialog #box class="ask">
      <p class="ask-title">Сигурни ли сте?</p>
      <p class="ask-body">{{ question() }}</p>
      @if (note()) {
        <p class="ask-note">{{ note() }}</p>
      }
      <p class="ask-buttons">
        <button class="ep-button ep-button-go" type="button" (click)="confirm()">Да</button>
        <button class="ep-button ep-button-danger" type="button" (click)="close()">Не</button>
      </p>
    </dialog>
  `,
  styles: `
    :host { display: inline-flex; }
    .ask {
      max-width: 380px; padding: 22px 24px; color: var(--ep-text); text-align: left;
      background: var(--ep-surface); border: 1px solid var(--ep-line);
      border-radius: var(--ep-radius); box-shadow: 0 18px 44px rgb(0 0 0 / 28%);
    }
    .ask::backdrop { background: rgb(0 0 0 / 45%); }
    .ask-title { margin: 0; font-family: var(--ep-serif); font-size: 1.15rem; color: var(--ep-text); }
    .ask-body { margin: 10px 0 0; line-height: 1.5; }
    .ask-note { margin: 8px 0 0; font-size: 0.85rem; color: var(--ep-muted); }
    .ask-buttons { display: flex; gap: 10px; justify-content: flex-end; margin: 20px 0 0; }
  `,
})
export class ConfirmButtonComponent {
  readonly label = input('Предаване');
  readonly question = input('Сигурни ли сте, че искате да предадете?');
  readonly note = input('');
  readonly tone = input<'go' | 'quiet'>('go');
  readonly disabled = input(false);

  readonly press = output<void>();

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('box');

  protected open(): void { this.dialog().nativeElement.showModal(); }
  protected close(): void { this.dialog().nativeElement.close(); }
  protected confirm(): void { this.close(); this.press.emit(); }
}
