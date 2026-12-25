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
  protected readonly checking = signal(false);
  protected readonly checkResult = signal<string | null>(null);
  protected readonly checkOk = signal(false);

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
    this.checkResult.set(null);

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

  protected async check(secret: string): Promise<void> {
    this.checking.set(true);
    this.checkResult.set(null);

    try {
      const tools = await this.askServer(secret);
      this.checkOk.set(true);
      this.checkResult.set(`Връзката работи. Claude вижда ${tools} инструмента.`);
    } catch (error) {
      this.checkOk.set(false);
      this.checkResult.set(error instanceof Error ? error.message : 'Връзката не се осъществи.');
    } finally {
      this.checking.set(false);
    }
  }

  private async askServer(secret: string): Promise<number> {
    const session = await this.openSession(secret);
    const response = await this.post(secret, { jsonrpc: '2.0', id: 2, method: 'tools/list' }, session);

    if (!response.ok) {
      throw new Error(`Сървърът отговори с ${response.status}.`);
    }

    const tools = this.readTools(await response.text());

    if (tools === null) {
      throw new Error('Отговорът на сървъра не можа да бъде разчетен.');
    }

    return tools;
  }

  private async openSession(secret: string): Promise<string> {
    const response = await this.post(secret, {
      jsonrpc: '2.0',
      id: 1,
      method: 'initialize',
      params: {
        protocolVersion: '2025-06-18',
        capabilities: {},
        clientInfo: { name: 'EduPlatform', version: '1' },
      },
    });

    if (response.status === 401) {
      throw new Error('Ключът не беше приет.');
    }

    if (!response.ok) {
      throw new Error(`Сървърът отговори с ${response.status}.`);
    }

    const session = response.headers.get('Mcp-Session-Id');

    if (session === null) {
      throw new Error('Сървърът не откри сесия.');
    }

    return session;
  }

  private post(secret: string, body: unknown, session?: string): Promise<Response> {
    const headers: Record<string, string> = {
      'Content-Type': 'application/json',
      Accept: 'application/json, text/event-stream',
      Authorization: `Bearer ${secret}`,
    };

    if (session !== undefined) {
      headers['Mcp-Session-Id'] = session;
    }

    return fetch('/mcp', { method: 'POST', headers, body: JSON.stringify(body) });
  }

  private readTools(body: string): number | null {
    for (const line of body.split('\n')) {
      if (!line.startsWith('data: ')) {
        continue;
      }

      const list = JSON.parse(line.slice(6))?.result?.tools;

      if (Array.isArray(list)) {
        return list.length;
      }
    }

    return null;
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
