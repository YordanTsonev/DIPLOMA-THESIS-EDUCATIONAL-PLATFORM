import { Injectable, signal } from '@angular/core';

export type ThemeChoice = 'light' | 'dark' | 'system';

const StorageKey = 'ep-theme';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly media =
    typeof window.matchMedia === 'function' ? window.matchMedia('(prefers-color-scheme: dark)') : null;

  readonly choice = signal<ThemeChoice>(this.read());

  constructor() {
    this.media?.addEventListener('change', () => {
      if (this.choice() === 'system') {
        this.apply();
      }
    });

    this.apply();
  }

  set(choice: ThemeChoice): void {
    this.choice.set(choice);
    localStorage.setItem(StorageKey, choice);
    this.apply();
  }

  private read(): ThemeChoice {
    const stored = localStorage.getItem(StorageKey);
    return stored === 'light' || stored === 'dark' || stored === 'system' ? stored : 'system';
  }

  private apply(): void {
    const dark = this.choice() === 'dark' || (this.choice() === 'system' && !!this.media?.matches);
    document.documentElement.setAttribute('data-theme', dark ? 'dark' : 'light');
  }
}
