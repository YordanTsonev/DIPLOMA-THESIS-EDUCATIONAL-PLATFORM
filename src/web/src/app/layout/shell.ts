import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';
import { UserRole } from '../core/auth/auth.models';
import { LogoComponent } from '../shared/logo';
import { Notification, NotificationsService } from '../core/notifications/notifications.service';

interface NavItem {
  readonly label: string;
  readonly route: string;
  readonly icon: string;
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
  imports: [RouterOutlet, RouterLink, RouterLinkActive, DatePipe, LogoComponent],
  styleUrl: './shell.scss',
  templateUrl: './shell.html',
  host: {
    '(document:click)': 'closeMenus()',
    '(document:keydown.escape)': 'closeMenus()',
  },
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

  protected readonly primary = computed(() => this.navigation().slice(0, TAB_COUNT));

  protected readonly secondary = computed(() => this.navigation().slice(TAB_COUNT));

  protected readonly moreOpen = signal(false);
  protected readonly accountOpen = signal(false);

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  protected readonly home = computed(() => this.navigation()[0]?.route ?? '/');

  protected readonly atHome = computed(() => this.url().split('?')[0] === this.home());

  protected readonly section = computed(() => {
    const current = this.url().split('?')[0];
    const match = [...this.navigation()]
      .filter((item) => current === item.route || current.startsWith(`${item.route}/`))
      .sort((left, right) => right.route.length - left.route.length)[0];

    if (match !== undefined) {
      return match.label;
    }

    if (current.startsWith('/announcements')) {
      return 'Съобщения';
    }

    return current.startsWith('/settings') ? 'Настройки' : '';
  });

  protected readonly today = new Date();

  protected readonly initials = computed(() => {
    const name = this.user()?.fullName ?? '';

    return name
      .split(' ')
      .filter((part) => part.length > 0)
      .slice(0, 2)
      .map((part) => part[0].toUpperCase())
      .join('');
  });

  protected toggleAccount(event: Event): void {
    event.stopPropagation();
    this.accountOpen.set(!this.accountOpen());
  }

  protected closeMenus(): void {
    this.accountOpen.set(false);
    this.panelOpen.set(false);
  }

  protected toggleMore(): void {
    this.moreOpen.set(!this.moreOpen());
  }

  protected closeMore(): void {
    this.moreOpen.set(false);
  }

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

  protected async togglePanel(event: Event): Promise<void> {
    event.stopPropagation();

    const open = !this.panelOpen();
    this.panelOpen.set(open);
    this.accountOpen.set(false);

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
const TAB_COUNT = 4;

const NAVIGATION: Readonly<Record<UserRole, readonly NavItem[]>> = {
  [UserRole.Student]: [
    { label: 'Начало', route: '/student', icon: '◆' },
    { label: 'Програма', route: '/student/timetable', icon: '▦' },
    { label: 'Календар', route: '/student/calendar', icon: '▤' },
    { label: 'Материали', route: '/student/materials', icon: '▣' },
    { label: 'Домашни', route: '/student/homework', icon: '✎' },
    { label: 'Тестове', route: '/student/exams', icon: '◷' },
    { label: 'Оценки', route: '/student/grades', icon: '★' },
    { label: 'Моето място', route: '/student/standing', icon: '◮' },
    { label: 'Отзиви', route: '/student/remarks', icon: '❝' },
    { label: 'Съобщения', route: '/announcements', icon: '✉' },
  ],
  [UserRole.Teacher]: [
    { label: 'Начало', route: '/teacher', icon: '◆' },
    { label: 'Класове', route: '/teacher/classes', icon: '▦' },
    { label: 'Програма', route: '/teacher/timetable', icon: '▦' },
    { label: 'Календар', route: '/teacher/calendar', icon: '▤' },
    { label: 'Материали', route: '/teacher/materials', icon: '▣' },
    { label: 'Домашни', route: '/teacher/homework', icon: '✎' },
    { label: 'Тестове', route: '/teacher/exams', icon: '◷' },
    { label: 'Дневник', route: '/teacher/gradebook', icon: '★' },
    { label: 'Моят клас', route: '/teacher/homeroom', icon: '◍' },
    { label: 'Съобщения', route: '/announcements', icon: '✉' },
  ],
  [UserRole.Parent]: [
    { label: 'Начало', route: '/parent', icon: '◆' },
    { label: 'Моите деца', route: '/parent/children', icon: '◍' },
    { label: 'Материали', route: '/parent/materials', icon: '▣' },
    { label: 'Календар', route: '/parent/calendar', icon: '▤' },
    { label: 'Съобщения', route: '/announcements', icon: '✉' },
  ],
  [UserRole.Admin]: [
    { label: 'Начало', route: '/admin', icon: '◆' },
    { label: 'Потребители', route: '/admin/users', icon: '◍' },
    { label: 'Класове', route: '/admin/classes', icon: '▦' },
    { label: 'Предмети', route: '/admin/subjects', icon: '▣' },
    { label: 'Срокове', route: '/admin/academic-years', icon: '◳' },
    { label: 'Календар', route: '/admin/calendar', icon: '▤' },
    { label: 'Състояние', route: '/admin/system', icon: '◷' },
    { label: 'Съобщения', route: '/announcements', icon: '✉' },
  ],
};
