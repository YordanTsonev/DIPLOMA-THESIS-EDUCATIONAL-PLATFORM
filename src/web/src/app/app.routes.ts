import { Routes } from '@angular/router';
import { anonymousGuard, authGuard, roleGuard } from './core/auth/auth.guards';
import { UserRole } from './core/auth/auth.models';

/**
 * Every component is loaded on demand, so the login screen does not ship the administration
 * table to a student who will never open it.
 */
export const routes: Routes = [
  {
    path: 'auth',
    canActivate: [anonymousGuard],
    children: [
      {
        path: 'login',
        loadComponent: () => import('./features/auth/login').then((m) => m.LoginComponent),
        title: 'Вход — EduPlatform',
      },
      {
        path: 'register',
        loadComponent: () => import('./features/auth/register').then((m) => m.RegisterComponent),
        title: 'Регистрация — EduPlatform',
      },
      {
        path: 'forgot-password',
        loadComponent: () =>
          import('./features/auth/forgot-password').then((m) => m.ForgotPasswordComponent),
        title: 'Забравена парола — EduPlatform',
      },
      {
        path: 'reset-password',
        loadComponent: () =>
          import('./features/auth/reset-password').then((m) => m.ResetPasswordComponent),
        title: 'Нова парола — EduPlatform',
      },
      { path: '', pathMatch: 'full', redirectTo: 'login' },
    ],
  },

  // Confirmation is reached from an e-mail, which a signed-in user may well click, so it sits
  // outside the anonymous-only group.
  {
    path: 'auth/confirm-email',
    loadComponent: () =>
      import('./features/auth/confirm-email').then((m) => m.ConfirmEmailComponent),
    title: 'Потвърждаване — EduPlatform',
  },

  {
    path: '',
    loadComponent: () => import('./layout/shell').then((m) => m.ShellComponent),
    canActivate: [authGuard],
    children: [
      {
        path: 'student',
        canActivate: [roleGuard(UserRole.Student)],
        children: [
          {
            path: '',
            loadComponent: () =>
              import('./features/dashboard/dashboard').then((m) => m.DashboardComponent),
            data: { audience: 'student' },
            title: 'Начало — EduPlatform',
          },
          {
            path: 'timetable',
            loadComponent: () =>
              import('./features/school/timetable').then((m) => m.TimetableComponent),
            title: 'Програма — EduPlatform',
          },
          {
            path: 'calendar',
            loadComponent: () =>
              import('./features/school/calendar').then((m) => m.CalendarComponent),
            title: 'Календар — EduPlatform',
          },
          {
            path: 'materials',
            loadComponent: () =>
              import('./features/materials/materials').then((m) => m.MaterialsComponent),
            title: 'Материали — EduPlatform',
          },
          {
            path: 'homework',
            loadComponent: () =>
              import('./features/homework/my-homework').then((m) => m.MyHomeworkComponent),
            title: 'Домашни — EduPlatform',
          },
          {
            path: 'exams',
            loadComponent: () =>
              import('./features/assessment/my-exams').then((m) => m.MyExamsComponent),
            title: 'Тестове — EduPlatform',
          },
          {
            path: 'exams/:examId/result',
            loadComponent: () =>
              import('./features/assessment/exam-result').then((m) => m.ExamResultComponent),
            title: 'Резултат — EduPlatform',
          },
          {
            path: 'exams/:examId',
            loadComponent: () =>
              import('./features/assessment/take-exam').then((m) => m.TakeExamComponent),
            title: 'Тест — EduPlatform',
          },
          {
            path: 'grades',
            loadComponent: () =>
              import('./features/gradebook/my-grades').then((m) => m.MyGradesComponent),
            title: 'Оценки — EduPlatform',
          },
          {
            path: 'standing',
            loadComponent: () =>
              import('./features/gradebook/standing').then((m) => m.StandingComponent),
            title: 'Моето място — EduPlatform',
          },
          {
            path: 'remarks',
            loadComponent: () =>
              import('./features/gradebook/remarks').then((m) => m.RemarksComponent),
            title: 'Отзиви — EduPlatform',
          },
          {
            path: 'grades/:assignmentId',
            loadComponent: () =>
              import('./features/gradebook/subject-grades').then((m) => m.SubjectGradesComponent),
            title: 'Предмет — EduPlatform',
          },
        ],
      },
      {
        path: 'teacher',
        canActivate: [roleGuard(UserRole.Teacher)],
        children: [
          {
            path: '',
            loadComponent: () =>
              import('./features/dashboard/dashboard').then((m) => m.DashboardComponent),
            data: { audience: 'teacher' },
            title: 'Начало — EduPlatform',
          },
          {
            path: 'classes',
            loadComponent: () =>
              import('./features/school/classes').then((m) => m.SchoolClassesComponent),
            title: 'Класове — EduPlatform',
          },
          {
            path: 'classes/:classId',
            loadComponent: () =>
              import('./features/school/class-detail').then((m) => m.SchoolClassDetailComponent),
            title: 'Клас — EduPlatform',
          },
          {
            path: 'timetable',
            loadComponent: () =>
              import('./features/school/timetable').then((m) => m.TimetableComponent),
            title: 'Програма — EduPlatform',
          },
          {
            path: 'calendar',
            loadComponent: () =>
              import('./features/school/calendar').then((m) => m.CalendarComponent),
            title: 'Календар — EduPlatform',
          },
          {
            path: 'materials',
            loadComponent: () =>
              import('./features/materials/materials').then((m) => m.MaterialsComponent),
            title: 'Материали — EduPlatform',
          },
          {
            path: 'homework',
            loadComponent: () =>
              import('./features/homework/teacher-homework').then(
                (m) => m.TeacherHomeworkComponent,
              ),
            title: 'Домашни — EduPlatform',
          },
          {
            path: 'exams/:examId/attempts/:attemptId',
            loadComponent: () =>
              import('./features/assessment/exam-attempt').then((m) => m.ExamAttemptComponent),
            title: 'Проверка — EduPlatform',
          },
          {
            path: 'exams/:examId',
            loadComponent: () =>
              import('./features/assessment/exam-detail').then((m) => m.ExamDetailComponent),
            title: 'Тест — EduPlatform',
          },
          {
            path: 'exams',
            loadComponent: () =>
              import('./features/assessment/exams').then((m) => m.ExamsComponent),
            title: 'Тестове — EduPlatform',
          },
          {
            path: 'gradebook',
            loadComponent: () =>
              import('./features/gradebook/class-gradebook').then((m) => m.ClassGradebookComponent),
            title: 'Дневник — EduPlatform',
          },
          {
            path: 'homeroom',
            loadComponent: () =>
              import('./features/gradebook/homeroom').then((m) => m.HomeroomComponent),
            title: 'Моят клас — EduPlatform',
          },
        ],
      },
      {
        path: 'parent',
        canActivate: [roleGuard(UserRole.Parent)],
        children: [
          {
            path: '',
            loadComponent: () =>
              import('./features/dashboard/dashboard').then((m) => m.DashboardComponent),
            data: { audience: 'parent' },
            title: 'Начало — EduPlatform',
          },
          {
            path: 'children',
            loadComponent: () =>
              import('./features/parent/my-children').then((m) => m.MyChildrenComponent),
            title: 'Моите деца — EduPlatform',
          },
          {
            path: 'children/:studentUserId/remarks',
            loadComponent: () =>
              import('./features/gradebook/remarks').then((m) => m.RemarksComponent),
            title: 'Отзиви — EduPlatform',
          },
          {
            path: 'calendar',
            loadComponent: () =>
              import('./features/school/calendar').then((m) => m.CalendarComponent),
            title: 'Календар — EduPlatform',
          },
          {
            path: 'materials',
            loadComponent: () =>
              import('./features/materials/materials').then((m) => m.MaterialsComponent),
            title: 'Материали — EduPlatform',
          },
        ],
      },
      {
        path: 'admin',
        canActivate: [roleGuard(UserRole.Admin)],
        children: [
          {
            path: '',
            loadComponent: () =>
              import('./features/dashboard/dashboard').then((m) => m.DashboardComponent),
            data: { audience: 'admin' },
            title: 'Начало — EduPlatform',
          },
          {
            path: 'users',
            loadComponent: () =>
              import('./features/admin/users').then((m) => m.AdminUsersComponent),
            title: 'Потребители — EduPlatform',
          },
          {
            path: 'users/:parentUserId/children',
            loadComponent: () =>
              import('./features/admin/parent-children').then((m) => m.ParentChildrenComponent),
            title: 'Деца — EduPlatform',
          },
          {
            path: 'classes',
            loadComponent: () =>
              import('./features/school/classes').then((m) => m.SchoolClassesComponent),
            title: 'Класове — EduPlatform',
          },
          {
            path: 'classes/:classId',
            loadComponent: () =>
              import('./features/school/class-detail').then((m) => m.SchoolClassDetailComponent),
            title: 'Клас — EduPlatform',
          },
          {
            path: 'classes/:classId/students/:studentUserId',
            loadComponent: () =>
              import('./features/school/student-record').then((m) => m.StudentRecordComponent),
            title: 'Ученик — EduPlatform',
          },
          {
            path: 'classes/:classId/schedule',
            loadComponent: () =>
              import('./features/school/class-schedule').then((m) => m.ClassScheduleComponent),
            title: 'Програма на класа — EduPlatform',
          },
          {
            path: 'calendar',
            loadComponent: () =>
              import('./features/school/calendar').then((m) => m.CalendarComponent),
            title: 'Календар — EduPlatform',
          },
          {
            path: 'materials',
            loadComponent: () =>
              import('./features/materials/materials').then((m) => m.MaterialsComponent),
            title: 'Материали — EduPlatform',
          },
          {
            path: 'subjects',
            loadComponent: () =>
              import('./features/school/subjects').then((m) => m.SchoolSubjectsComponent),
            title: 'Предмети — EduPlatform',
          },
          {
            path: 'academic-years',
            loadComponent: () =>
              import('./features/school/academic-years').then((m) => m.SchoolAcademicYearsComponent),
            title: 'Учебни години — EduPlatform',
          },
          {
            path: 'system',
            loadComponent: () =>
              import('./features/system-status/system-status').then((m) => m.SystemStatusComponent),
            title: 'Състояние — EduPlatform',
          },
        ],
      },

      {
        path: 'profile',
        loadComponent: () => import('./features/profile/profile').then((m) => m.ProfileComponent),
        title: 'Профил — EduPlatform',
      },

      {
        path: 'announcements',
        loadComponent: () =>
          import('./features/communication/announcements').then((m) => m.AnnouncementsComponent),
        title: 'Съобщения — EduPlatform',
      },

      {
        path: 'announcements/:announcementId',
        loadComponent: () =>
          import('./features/communication/announcement-detail').then(
            (m) => m.AnnouncementDetailComponent,
          ),
        title: 'Съобщение — EduPlatform',
      },

      {
        path: 'settings',
        loadComponent: () =>
          import('./features/settings/settings').then((m) => m.SettingsComponent),
        title: 'Настройки — EduPlatform',
      },

      // Lands the user on the home for whichever role they hold.
      {
        path: '',
        pathMatch: 'full',
        loadComponent: () =>
          import('./features/home-redirect').then((m) => m.HomeRedirectComponent),
      },
    ],
  },

  { path: '**', redirectTo: '' },
];
