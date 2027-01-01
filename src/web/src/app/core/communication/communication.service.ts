import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface Announcement {
  readonly id: string;
  readonly authorUserId: string;
  readonly authorName: string;
  readonly audience: string;
  readonly schoolClassId: string | null;
  readonly schoolClassName: string | null;
  readonly recipientUserId: string | null;
  readonly recipientName: string | null;
  readonly title: string;
  readonly body: string;
  readonly publishedAt: string;
  readonly editableUntil: string;
  readonly editedAt: string | null;
  readonly recipientCount: number;
}

export interface AnnouncementReply {
  readonly id: string;
  readonly announcementId: string;
  readonly authorUserId: string;
  readonly authorName: string;
  readonly body: string;
  readonly postedAt: string;
}

export interface AnnouncementTarget {
  readonly schoolClassId: string;
  readonly displayName: string;
}

export interface AnnouncementPerson {
  readonly userId: string;
  readonly fullName: string;
}

export interface AnnouncementTargets {
  readonly audiences: readonly string[];
  readonly classes: readonly AnnouncementTarget[];
  readonly teachers: readonly AnnouncementPerson[];
}

export const AUDIENCE_LABELS: Record<string, string> = {
  School: 'Цялото училище',
  SchoolClass: 'Към конкретен клас',
  Teachers: 'Към всички учители',
  Students: 'Към всички ученици',
  Teacher: 'Към конкретен учител',
  Student: 'Към конкретен ученик',
};

@Injectable({ providedIn: 'root' })
export class CommunicationService {
  private readonly http = inject(HttpClient);

  list(): Promise<Announcement[]> {
    return firstValueFrom(this.http.get<Announcement[]>('/api/v1/announcements'));
  }

  find(announcementId: string): Promise<Announcement> {
    return firstValueFrom(
      this.http.get<Announcement>(`/api/v1/announcements/${announcementId}`),
    );
  }

  edit(announcementId: string, title: string, body: string): Promise<Announcement> {
    return firstValueFrom(
      this.http.put<Announcement>(`/api/v1/announcements/${announcementId}`, { title, body }),
    );
  }

  replies(announcementId: string): Promise<AnnouncementReply[]> {
    return firstValueFrom(
      this.http.get<AnnouncementReply[]>(`/api/v1/announcements/${announcementId}/replies`),
    );
  }

  reply(announcementId: string, body: string): Promise<AnnouncementReply> {
    return firstValueFrom(
      this.http.post<AnnouncementReply>(`/api/v1/announcements/${announcementId}/replies`, { body }),
    );
  }

  remove(announcementId: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`/api/v1/announcements/${announcementId}`));
  }

  removeReply(announcementId: string, replyId: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/v1/announcements/${announcementId}/replies/${replyId}`),
    );
  }

  targets(): Promise<AnnouncementTargets> {
    return firstValueFrom(this.http.get<AnnouncementTargets>('/api/v1/announcements/targets'));
  }

  publish(payload: {
    audience: string;
    schoolClassId: string | null;
    recipientUserId: string | null;
    title: string;
    body: string;
  }): Promise<Announcement> {
    return firstValueFrom(this.http.post<Announcement>('/api/v1/announcements', payload));
  }
}
