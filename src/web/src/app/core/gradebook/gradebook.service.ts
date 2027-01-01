import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { SchoolClass } from '../school/school.models';

export interface Grade {
  readonly id: string;
  readonly studentUserId: string;
  readonly studentName: string;
  readonly teachingAssignmentId: string;
  readonly subjectName: string;
  readonly value: number;
  readonly kind: string;
  readonly reason: string;
  readonly comment: string | null;
  readonly givenAt: string;
  readonly termNumber: number | null;
}

export interface TermPerformance {
  readonly number: number;
  readonly currentGrades: readonly Grade[];
  readonly termGrade: Grade | null;
  readonly average: number | null;
}

export interface StudentRow {
  readonly studentUserId: string;
  readonly studentName: string;
  readonly grades: readonly Grade[];
  readonly average: number | null;
  readonly unexcusedAbsences: number;
  readonly excusedAbsences: number;
  readonly lateArrivals: number;
  readonly absences: readonly Absence[];
  readonly terms: readonly TermPerformance[];
  readonly annualGrade: Grade | null;
}

export interface ClassGradebook {
  readonly teachingAssignmentId: string;
  readonly subjectName: string;
  readonly schoolClassName: string;
  readonly students: readonly StudentRow[];
}

export interface StandingRank {
  readonly label: string;
  readonly position: number | null;
  readonly total: number;
}

export interface TrendPoint {
  readonly week: string;
  readonly student: number | null;
  readonly classAverage: number | null;
  readonly schoolAverage: number | null;
}

export interface StudentStanding {
  readonly average: number | null;
  readonly gradeCount: number;
  readonly classRank: StandingRank;
  readonly gradeRank: StandingRank;
  readonly schoolRank: StandingRank;
  readonly averageTrend: readonly TrendPoint[];
  readonly countTrend: readonly TrendPoint[];
}

export interface Absence {
  readonly id: string;
  readonly studentUserId: string;
  readonly studentName: string;
  readonly teachingAssignmentId: string;
  readonly subjectName: string;
  readonly date: string;
  readonly period: number;
  readonly kind: string;
  readonly note: string | null;
  readonly excusedFor: ExcuseReason | null;
  readonly excusedAt: string | null;
}

export type ExcuseReason = 'Medical' | 'Family' | 'Other';

export const EXCUSE_REASONS: readonly { value: ExcuseReason; label: string }[] = [
  { value: 'Medical', label: 'Медицински причини' },
  { value: 'Family', label: 'Семейни причини' },
  { value: 'Other', label: 'Други' },
];

export function excuseLabel(reason: ExcuseReason | null): string {
  return EXCUSE_REASONS.find((item) => item.value === reason)?.label ?? 'Други';
}

export interface SubjectPerformance {
  readonly teachingAssignmentId: string;
  readonly subjectName: string;
  readonly grades: readonly Grade[];
  readonly average: number | null;
  readonly unexcusedAbsences: number;
  readonly excusedAbsences: number;
  readonly lateArrivals: number;
  readonly absences: readonly Absence[];
  readonly terms: readonly TermPerformance[];
  readonly annualGrade: Grade | null;
}

export interface Remark {
  readonly id: string;
  readonly studentUserId: string;
  readonly studentName: string;
  readonly teachingAssignmentId: string;
  readonly subjectName: string;
  readonly kind: string;
  readonly text: string;
  readonly teacherUserId: string;
  readonly teacherName: string;
  readonly givenAt: string;
}

export interface SubjectRemarks {
  readonly teachingAssignmentId: string;
  readonly subjectName: string;
  readonly teacherName: string;
  readonly warnings: number;
  readonly praises: number;
  readonly remarks: readonly Remark[];
}

export interface StudentRemarks {
  readonly studentUserId: string;
  readonly studentName: string;
  readonly subjects: readonly SubjectRemarks[];
}

export const REMARK_KINDS = [
  { value: 'Praise', label: 'Похвала' },
  { value: 'Warning', label: 'Забележка' },
];

export interface StudentReport {
  readonly studentUserId: string;
  readonly studentName: string;
  readonly subjects: readonly SubjectPerformance[];
  readonly overallAverage: number | null;
}

export const GRADE_REASONS = [
  { value: 'Oral', label: 'Устно изпитване' },
  { value: 'Written', label: 'Писмена работа' },
  { value: 'Test', label: 'Тест' },
  { value: 'Homework', label: 'Домашна работа' },
  { value: 'Project', label: 'Проект' },
  { value: 'Activity', label: 'Активност' },
];

export const GRADE_REASON_LABELS: Readonly<Record<string, string>> = Object.fromEntries(
  GRADE_REASONS.map((reason) => [reason.value, reason.label]),
);

export const GRADE_KINDS = [
  { value: 'Current', label: 'Текуща' },
  { value: 'Term', label: 'Срочна' },
  { value: 'Annual', label: 'Годишна' },
];

export const GRADE_KIND_LABELS: Readonly<Record<string, string>> = Object.fromEntries(
  GRADE_KINDS.map((kind) => [kind.value, kind.label]),
);

export const ABSENCE_KINDS = [
  { value: 'Unexcused', label: 'Неизвинено' },
  { value: 'Excused', label: 'Извинено' },
  { value: 'Late', label: 'Закъснение' },
];

export function absenceLabel(kind: string): string {
  return ABSENCE_KINDS.find((item) => item.value === kind)?.label ?? kind;
}

@Injectable({ providedIn: 'root' })
export class GradebookService {
  private readonly http = inject(HttpClient);

  classGradebook(teachingAssignmentId: string): Promise<ClassGradebook> {
    return firstValueFrom(
      this.http.get<ClassGradebook>(`/api/v1/gradebook/class/${teachingAssignmentId}`),
    );
  }

  standing(studentUserId: string, months: number): Promise<StudentStanding> {
    return firstValueFrom(
      this.http.get<StudentStanding>(
        `/api/v1/gradebook/standing/${studentUserId}?months=${months}`,
      ),
    );
  }

  myReport(): Promise<StudentReport> {
    return firstValueFrom(this.http.get<StudentReport>('/api/v1/gradebook/me'));
  }

  myRemarks(): Promise<StudentRemarks> {
    return firstValueFrom(this.http.get<StudentRemarks>('/api/v1/gradebook/remarks/me'));
  }

  studentRemarks(studentUserId: string): Promise<StudentRemarks> {
    return firstValueFrom(
      this.http.get<StudentRemarks>(`/api/v1/gradebook/remarks/students/${studentUserId}`),
    );
  }

  classRemarks(teachingAssignmentId: string): Promise<Remark[]> {
    return firstValueFrom(
      this.http.get<Remark[]>(`/api/v1/gradebook/remarks/class/${teachingAssignmentId}`),
    );
  }

  writeRemark(payload: {
    studentUserId: string;
    teachingAssignmentId: string;
    kind: string;
    text: string;
  }): Promise<Remark> {
    return firstValueFrom(this.http.post<Remark>('/api/v1/gradebook/remarks', payload));
  }

  deleteRemark(id: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`/api/v1/gradebook/remarks/${id}`));
  }

  studentReport(studentUserId: string): Promise<StudentReport> {
    return firstValueFrom(
      this.http.get<StudentReport>(`/api/v1/gradebook/students/${studentUserId}`),
    );
  }

  giveGrade(payload: {
    studentUserId: string;
    teachingAssignmentId: string;
    value: number;
    kind: string;
    reason: string;
    comment: string | null;
  }): Promise<Grade> {
    return firstValueFrom(this.http.post<Grade>('/api/v1/gradebook/grades', payload));
  }

  deleteGrade(id: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`/api/v1/gradebook/grades/${id}`));
  }

  homeroomClasses(): Promise<readonly SchoolClass[]> {
    return firstValueFrom(
      this.http.get<readonly SchoolClass[]>('/api/v1/gradebook/homeroom/classes'),
    );
  }

  homeroomAbsences(schoolClassId: string | null): Promise<readonly Absence[]> {
    const params = schoolClassId ? { params: { schoolClassId } } : {};
    return firstValueFrom(
      this.http.get<readonly Absence[]>('/api/v1/gradebook/homeroom/absences', params),
    );
  }

  excuseAbsence(id: string, reason: ExcuseReason, note: string | null): Promise<Absence> {
    return firstValueFrom(
      this.http.put<Absence>(`/api/v1/gradebook/absences/${id}/excuse`, { reason, note }),
    );
  }

  recordAbsence(payload: {
    studentUserId: string;
    teachingAssignmentId: string;
    date: string;
    period: number;
    kind: string;
    note: string | null;
  }): Promise<unknown> {
    return firstValueFrom(this.http.post('/api/v1/gradebook/absences', payload));
  }
}
