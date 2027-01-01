import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { UserRole } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';

const ROLE_LABELS: Readonly<Record<UserRole, string>> = {
  [UserRole.Student]: 'Ученик',
  [UserRole.Teacher]: 'Учител',
  [UserRole.Parent]: 'Родител',
  [UserRole.Admin]: 'Администратор',
};

@Component({
  selector: 'app-profile',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe],
  styleUrl: './profile.scss',
  templateUrl: './profile.html',
})
export class ProfileComponent {
  private readonly auth = inject(AuthService);

  protected readonly user = this.auth.user;

  protected readonly roleLabel = computed(() => {
    const role = this.auth.role();
    return role === null ? '' : ROLE_LABELS[role];
  });

  protected readonly initials = computed(() => {
    const current = this.user();

    if (current === null) {
      return '';
    }

    return `${current.firstName.charAt(0)}${current.lastName.charAt(0)}`.toUpperCase();
  });
}
