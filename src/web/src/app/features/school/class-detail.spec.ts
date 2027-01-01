import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { UserRole } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';
import { SchoolClassDetailComponent } from './class-detail';

const CLASS_ID = 'class-1';

const SCHOOL_CLASS = {
  id: CLASS_ID,
  academicYearId: 'year-1',
  grade: 9,
  section: 'А',
  displayName: '9А',
  studentCount: 0,
  homeroomTeacherId: null,
  homeroomTeacherName: null,
};

const USERS_URL = '/api/v1/users';

const EMPTY_PAGE = {
  items: [],
  page: 1,
  pageSize: 100,
  totalCount: 0,
  totalPages: 0,
};

async function settle(): Promise<void> {
  await new Promise((resolve) => setTimeout(resolve, 0));
}

async function setup(role: UserRole): Promise<{
  http: HttpTestingController;
  fixture: ComponentFixture<SchoolClassDetailComponent>;
}> {
  TestBed.configureTestingModule({
    imports: [SchoolClassDetailComponent],
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: AuthService, useValue: { role: signal(role) } },
      provideRouter([]),
    ],
  });

  const http = TestBed.inject(HttpTestingController);
  const fixture = TestBed.createComponent(SchoolClassDetailComponent);
  fixture.componentRef.setInput('classId', CLASS_ID);
  fixture.detectChanges();

  http.expectOne((request) => request.url === '/api/v1/classes').flush([SCHOOL_CLASS]);
  await settle();

  http.expectOne(`/api/v1/classes/${CLASS_ID}/students`).flush([]);
  http.expectOne((request) => request.url === '/api/v1/teaching-assignments').flush([]);
  await settle();

  return { http, fixture };
}

function text(fixture: ComponentFixture<SchoolClassDetailComponent>): string {
  fixture.detectChanges();
  return (fixture.nativeElement as HTMLElement).textContent ?? '';
}

describe('SchoolClassDetailComponent', () => {
  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
  });

  it('never calls the admin-only users endpoint for a teacher', async () => {
    const { http } = await setup(UserRole.Teacher);

    http.expectNone((request) => request.url === USERS_URL);
  });

  it('hides the enrolment form from a teacher', async () => {
    const { fixture } = await setup(UserRole.Teacher);

    expect(text(fixture)).not.toContain('Записване на ученик');
  });

  it('shows the class it was asked for', async () => {
    const { fixture } = await setup(UserRole.Teacher);

    expect(text(fixture)).toContain('9А');
  });

  it('loads teachers and subjects for an admin', async () => {
    const { http } = await setup(UserRole.Admin);

    http.expectOne((request) => request.url === USERS_URL).flush(EMPTY_PAGE);
    await settle();

    http.expectOne((request) => request.url === USERS_URL).flush(EMPTY_PAGE);
    http.expectOne((request) => request.url === '/api/v1/subjects').flush([]);
    await settle();
  });
});
