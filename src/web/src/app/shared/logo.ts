import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'app-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="logo" [class.is-compact]="compact()">
      <svg viewBox="0 0 40 40" aria-hidden="true" focusable="false">
        <g fill="none" stroke="currentColor" stroke-width="2.6">
          <rect x="6.3" y="3.7" width="27" height="9.4" rx="4.7" />
          <rect x="6.3" y="15.3" width="27" height="9.4" rx="4.7" />
          <rect x="6.3" y="26.9" width="27" height="9.4" rx="4.7" />
          <path d="M12.4 3.7v9.4" />
          <path d="M12.4 15.3v9.4" />
          <path d="M12.4 26.9v9.4" />
        </g>
      </svg>
      <span class="word">
        <b>Edu</b>Nova
      </span>
    </span>
  `,
  styles: `
    .logo {
      display: inline-flex;
      align-items: center;
      gap: 10px;
      color: var(--ep-ink);
      font-family: var(--ep-sans);
      line-height: 1;
    }

    svg {
      width: 32px;
      height: 32px;
      flex: none;
    }

    .word {
      font-size: 1.375rem;
      letter-spacing: -0.01em;
      font-weight: 400;
    }

    .word b {
      font-weight: 700;
    }

    .is-compact svg {
      width: 25px;
      height: 25px;
    }

    .is-compact .word {
      font-size: 1.0625rem;
    }
  `,
})
export class LogoComponent {
  readonly compact = input(false);
}
