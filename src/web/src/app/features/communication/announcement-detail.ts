import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { UserRole } from '../../core/auth/auth.models';
import { describeError } from '../../core/auth/problem-details';
import { Announcement, CommunicationService } from '../../core/communication/communication.service';

@Component({
  selector: 'app-announcement-detail',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink],
  styleUrl: './announcements.scss',
  templateUrl: './announcement-detail.html',
})
export class AnnouncementDetailComponent implements OnInit {
  private readonly communication = inject(CommunicationService);
  private readonly auth = inject(AuthService);

  readonly announcementId = input.required<string>();

  protected readonly announcement = signal<Announcement | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly mayPublish = computed(() => {
    const role = this.auth.role();
    return role === UserRole.Teacher || role === UserRole.Admin;
  });

  async ngOnInit(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);

    try {
      this.announcement.set(await this.communication.find(this.announcementId()));
    } catch (failure) {
      this.error.set(describeError(failure));
    } finally {
      this.loading.set(false);
    }
  }

  protected audience(announcement: Announcement): string {
    return announcement.schoolClassName ?? 'Цялото училище';
  }
}
