import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ThemeChoice, ThemeService } from '../../core/settings/theme.service';

@Component({
  selector: 'ep-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './settings.html',
  styleUrl: './settings.scss',
})
export class SettingsComponent {
  private readonly theme = inject(ThemeService);

  protected readonly choice = this.theme.choice;

  protected readonly options: readonly { value: ThemeChoice; label: string; hint: string }[] = [
    { value: 'light', label: 'Светла', hint: 'Хартия и мастило, както досега.' },
    { value: 'dark', label: 'Тъмна', hint: 'По-малко светлина вечер.' },
    { value: 'system', label: 'Както е в устройството', hint: 'Следва настройката на телефона или компютъра.' },
  ];

  protected choose(value: ThemeChoice): void {
    this.theme.set(value);
  }
}
