import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth/auth.service';
import { UserRole } from '../core/auth/auth.models';
import { Notification, NotificationsService } from '../core/notifications/notifications.service';

interface NavItem {
  readonly label: string;
  readonly route: string;
}

/**
 * The frame around every signed-in screen: header, role-specific navigation, sign-out.
 *
 * The menu is derived from the role rather than filtered in the template, so adding a role in a
 * later phase means adding one entry to this map and nothing else.
 */
@Component({
  selector: 'app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  styleUrl: './shell.scss',
  templateUrl: './shell.html',
})
export class ShellComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly notifications = inject(NotificationsService);
  private readonly router = inject(Router);

  protected readonly user = this.auth.user;
  protected readonly feed = this.notifications.items;
  protected readonly unreadCount = this.notifications.unreadCount;
  protected readonly panelOpen = signal(false);

  protected readonly roleLabel = computed(() => {
    const role = this.auth.role();
    return role === null ? '' : ROLE_LABELS[role];
  });

  protected readonly navigation = computed<readonly NavItem[]>(() => {
    const role = this.auth.role();
    return role === null ? [] : NAVIGATION[role];
  });

  async ngOnInit(): Promise<void> {
    await this.reload();
    await this.notifications.connect();
  }

  private async reload(): Promise<void> {
    try {
      await this.notifications.refresh();
    } catch {
      await this.notifications.clear();
    }
  }

  protected async togglePanel(): Promise<void> {
    const open = !this.panelOpen();
    this.panelOpen.set(open);

    if (open) {
      await this.reload();
    }
  }

  protected async open(item: Notification): Promise<void> {
    if (!item.isRead) {
      try {
        await this.notifications.markRead(item.id);
      } catch {
        this.panelOpen.set(false);
      }
    }

    this.panelOpen.set(false);

    if (item.link) {
      await this.router.navigateByUrl(item.link);
    }
  }

  protected async markAllRead(): Promise<void> {
    try {
      await this.notifications.markAllRead();
    } catch {
      this.panelOpen.set(false);
    }
  }

  protected async signOut(): Promise<void> {
    await this.notifications.clear();
    await this.auth.logout();
  }
}

const ROLE_LABELS: Readonly<Record<UserRole, string>> = {
  [UserRole.Student]: 'Ученик',
  [UserRole.Teacher]: 'Учител',
  [UserRole.Parent]: 'Родител',
  [UserRole.Admin]: 'Администратор',
};

/**
 * Menu entries per role. Most point at placeholders until the phase that builds them lands,
 * so the shape of the product is visible from the start.
 */
const NAVIGATION: Readonly<Record<UserRole, readonly NavItem[]>> = {
  [UserRole.Student]: [
    { label: 'Начало', route: '/student' },
    { label: 'Програма', route: '/student/timetable' },
    { label: 'Календар', route: '/student/calendar' },
    { label: 'Материали', route: '/student/materials' },
    { label: 'Домашни', route: '/student/homework' },
    { label: 'Тестове', route: '/student/exams' },
    { label: 'Оценки', route: '/student/grades' },
  ],
  [UserRole.Teacher]: [
    { label: 'Начало', route: '/teacher' },
    { label: 'Класове', route: '/teacher/classes' },
    { label: 'Програма', route: '/teacher/timetable' },
    { label: 'Календар', route: '/teacher/calendar' },
    { label: 'Материали', route: '/teacher/materials' },
    { label: 'Домашни', route: '/teacher/homework' },
    { label: 'Тестове', route: '/teacher/exams' },
    { label: 'Дневник', route: '/teacher/gradebook' },
    { label: 'Моят клас', route: '/teacher/homeroom' },
  ],
  [UserRole.Parent]: [
    { label: 'Начало', route: '/parent' },
    { label: 'Моите деца', route: '/parent/children' },
    { label: 'Материали', route: '/parent/materials' },
    { label: 'Календар', route: '/parent/calendar' },
  ],
  [UserRole.Admin]: [
    { label: 'Начало', route: '/admin' },
    { label: 'Потребители', route: '/admin/users' },
    { label: 'Класове', route: '/admin/classes' },
    { label: 'Предмети', route: '/admin/subjects' },
    { label: 'Календар', route: '/admin/calendar' },
    { label: 'Състояние', route: '/admin/system' },
  ],
};
