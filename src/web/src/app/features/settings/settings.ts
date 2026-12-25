import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AccessKey, IssuedAccessKey } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';
import { describeError } from '../../core/auth/problem-details';
import { ThemeChoice, ThemeService } from '../../core/settings/theme.service';

@Component({
  selector: 'ep-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, DatePipe],
  templateUrl: './settings.html',
  styleUrl: './settings.scss',
})
export class SettingsComponent implements OnInit {
  private readonly theme = inject(ThemeService);
  private readonly auth = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);

  protected readonly choice = this.theme.choice;

  protected readonly options: readonly { value: ThemeChoice; label: string; hint: string }[] = [
    { value: 'light', label: 'Светла', hint: 'Хартия и мастило, както досега.' },
    { value: 'dark', label: 'Тъмна', hint: 'По-малко светлина вечер.' },
    { value: 'system', label: 'Както е в устройството', hint: 'Следва настройката на телефона или компютъра.' },
  ];

  protected readonly keys = signal<readonly AccessKey[]>([]);
  protected readonly issued = signal<IssuedAccessKey | null>(null);
  protected readonly keysLoading = signal(false);
  protected readonly busy = signal(false);
  protected readonly copied = signal<string | null>(null);
  protected readonly keyError = signal<string | null>(null);

  protected readonly mcpUrl = `${window.location.origin}/mcp`;

  protected readonly isLocal = ['localhost', '127.0.0.1', '[::1]'].includes(
    window.location.hostname,
  );

  protected readonly keyForm = this.formBuilder.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(60)]],
  });

  async ngOnInit(): Promise<void> {
    await this.loadKeys();
  }

  protected choose(value: ThemeChoice): void {
    this.theme.set(value);
  }

  private async loadKeys(): Promise<void> {
    this.keysLoading.set(true);

    try {
      this.keys.set(await this.auth.accessKeys());
    } catch (error) {
      this.keyError.set(describeError(error));
    } finally {
      this.keysLoading.set(false);
    }
  }

  protected state(key: AccessKey): string {
    if (key.isRevoked) {
      return 'отнет';
    }

    return new Date(key.expiresAt) <= new Date() ? 'изтекъл' : 'активен';
  }

  protected async issue(): Promise<void> {
    if (this.keyForm.invalid || this.busy()) {
      this.keyForm.markAllAsTouched();
      return;
    }

    this.busy.set(true);
    this.keyError.set(null);
    this.issued.set(null);
    this.copied.set(null);

    try {
      this.issued.set(await this.auth.issueAccessKey(this.keyForm.getRawValue().name.trim()));
      this.keyForm.reset();
      await this.loadKeys();
    } catch (error) {
      this.keyError.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async revoke(key: AccessKey): Promise<void> {
    this.busy.set(true);
    this.keyError.set(null);

    try {
      await this.auth.revokeAccessKey(key.id);

      if (this.issued()?.id === key.id) {
        this.issued.set(null);
      }

      await this.loadKeys();
    } catch (error) {
      this.keyError.set(describeError(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async copy(value: string, slot: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(value);
      this.copied.set(slot);
    } catch {
      this.copied.set(null);
    }
  }
}
