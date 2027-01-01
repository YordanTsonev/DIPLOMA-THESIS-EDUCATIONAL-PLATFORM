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
        title: 'Вход — EduNova',
      },
      {
        path: 'register',
        loadComponent: () => import('./features/auth/register').then((m) => m.RegisterComponent),
        title: 'Регистрация — EduNova',
      },
      {
        path: 'forgot-password',
        loadComponent: () =>
          import('./features/auth/forgot-password').then((m) => m.ForgotPasswordComponent),
        title: 'Забравена парола — EduNova',
      },
      {
        path: 'reset-password',
        loadComponent: () =>
          import('./features/auth/reset-password').then((m) => m.ResetPasswordComponent),
        title: 'Нова парола — EduNova',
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
    title: 'Потвърждаване — EduNova',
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
            title: 'Начало — EduNova',
          },
          {
            path: 'timetable',
            loadComponent: () =>
              import('./features/school/timetable').then((m) => m.TimetableComponent),
            title: 'Програма — EduNova',
          },
          {
            path: 'calendar',
            loadComponent: () =>
              import('./features/school/calendar').then((m) => m.CalendarComponent),
            title: 'Календар — EduNova',
          },
          {
            path: 'materials',
            loadComponent: () =>
              import('./features/materials/materials').then((m) => m.MaterialsComponent),
            title: 'Материали — EduNova',
          },
          {
            path: 'homework',
            loadComponent: () =>
              import('./features/homework/my-homework').then((m) => m.MyHomeworkComponent),
            title: 'Домашни — EduNova',
          },
          {
            path: 'exams',
            loadComponent: () =>
              import('./features/assessment/my-exams').then((m) => m.MyExamsComponent),
            title: 'Тестове — EduNova',
          },
          {
            path: 'exams/:examId/result',
            loadComponent: () =>
              import('./features/assessment/exam-result').then((m) => m.ExamResultComponent),
            title: 'Резултат — EduNova',
          },
          {
            path: 'exams/:examId',
            loadComponent: () =>
              import('./features/assessment/take-exam').then((m) => m.TakeExamComponent),
            title: 'Тест — EduNova',
          },
          {
            path: 'grades',
            loadComponent: () =>
              import('./features/gradebook/my-grades').then((m) => m.MyGradesComponent),
            title: 'Оценки — EduNova',
          },
          {
            path: 'standing',
            loadComponent: () =>
              import('./features/gradebook/standing').then((m) => m.StandingComponent),
            title: 'Моето място — EduNova',
          },
          {
            path: 'remarks',
            loadComponent: () =>
              import('./features/gradebook/remarks').then((m) => m.RemarksComponent),
            title: 'Отзиви — EduNova',
          },
          {
            path: 'grades/:assignmentId',
            loadComponent: () =>
              import('./features/gradebook/subject-grades').then((m) => m.SubjectGradesComponent),
            title: 'Предмет — EduNova',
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
            title: 'Начало — EduNova',
          },
          {
            path: 'classes',
            loadComponent: () =>
              import('./features/school/classes').then((m) => m.SchoolClassesComponent),
            title: 'Класове — EduNova',
          },
          {
            path: 'classes/:classId',
            loadComponent: () =>
              import('./features/school/class-detail').then((m) => m.SchoolClassDetailComponent),
            title: 'Клас — EduNova',
          },
          {
            path: 'timetable',
            loadComponent: () =>
              import('./features/school/timetable').then((m) => m.TimetableComponent),
            title: 'Програма — EduNova',
          },
          {
            path: 'calendar',
            loadComponent: () =>
              import('./features/school/calendar').then((m) => m.CalendarComponent),
            title: 'Календар — EduNova',
          },
          {
            path: 'materials',
            loadComponent: () =>
              import('./features/materials/materials').then((m) => m.MaterialsComponent),
            title: 'Материали — EduNova',
          },
          {
            path: 'homework',
            loadComponent: () =>
              import('./features/homework/teacher-homework').then(
                (m) => m.TeacherHomeworkComponent,
              ),
            title: 'Домашни — EduNova',
          },
          {
            path: 'exams/:examId/attempts/:attemptId',
            loadComponent: () =>
              import('./features/assessment/exam-attempt').then((m) => m.ExamAttemptComponent),
            title: 'Проверка — EduNova',
          },
          {
            path: 'exams/:examId',
            loadComponent: () =>
              import('./features/assessment/exam-detail').then((m) => m.ExamDetailComponent),
            title: 'Тест — EduNova',
          },
          {
            path: 'exams',
            loadComponent: () =>
              import('./features/assessment/exams').then((m) => m.ExamsComponent),
            title: 'Тестове — EduNova',
          },
          {
            path: 'gradebook',
            loadComponent: () =>
              import('./features/gradebook/class-gradebook').then((m) => m.ClassGradebookComponent),
            title: 'Дневник — EduNova',
          },
          {
            path: 'homeroom',
            loadComponent: () =>
              import('./features/gradebook/homeroom').then((m) => m.HomeroomComponent),
            title: 'Моят клас — EduNova',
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
            title: 'Начало — EduNova',
          },
          {
            path: 'children',
            loadComponent: () =>
              import('./features/parent/my-children').then((m) => m.MyChildrenComponent),
            title: 'Моите деца — EduNova',
          },
          {
            path: 'children/:studentUserId/remarks',
            loadComponent: () =>
              import('./features/gradebook/remarks').then((m) => m.RemarksComponent),
            title: 'Отзиви — EduNova',
          },
          {
            path: 'calendar',
            loadComponent: () =>
              import('./features/school/calendar').then((m) => m.CalendarComponent),
            title: 'Календар — EduNova',
          },
          {
            path: 'materials',
            loadComponent: () =>
              import('./features/materials/materials').then((m) => m.MaterialsComponent),
            title: 'Материали — EduNova',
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
            title: 'Начало — EduNova',
          },
          {
            path: 'users',
            loadComponent: () =>
              import('./features/admin/users').then((m) => m.AdminUsersComponent),
            title: 'Потребители — EduNova',
          },
          {
            path: 'users/:parentUserId/children',
            loadComponent: () =>
              import('./features/admin/parent-children').then((m) => m.ParentChildrenComponent),
            title: 'Деца — EduNova',
          },
          {
            path: 'classes',
            loadComponent: () =>
              import('./features/school/classes').then((m) => m.SchoolClassesComponent),
            title: 'Класове — EduNova',
          },
          {
            path: 'classes/:classId',
            loadComponent: () =>
              import('./features/school/class-detail').then((m) => m.SchoolClassDetailComponent),
            title: 'Клас — EduNova',
          },
          {
            path: 'classes/:classId/students/:studentUserId',
            loadComponent: () =>
              import('./features/school/student-record').then((m) => m.StudentRecordComponent),
            title: 'Ученик — EduNova',
          },
          {
            path: 'classes/:classId/schedule',
            loadComponent: () =>
              import('./features/school/class-schedule').then((m) => m.ClassScheduleComponent),
            title: 'Програма на класа — EduNova',
          },
          {
            path: 'calendar',
            loadComponent: () =>
              import('./features/school/calendar').then((m) => m.CalendarComponent),
            title: 'Календар — EduNova',
          },
          {
            path: 'materials',
            loadComponent: () =>
              import('./features/materials/materials').then((m) => m.MaterialsComponent),
            title: 'Материали — EduNova',
          },
          {
            path: 'subjects',
            loadComponent: () =>
              import('./features/school/subjects').then((m) => m.SchoolSubjectsComponent),
            title: 'Предмети — EduNova',
          },
          {
            path: 'academic-years',
            loadComponent: () =>
              import('./features/school/academic-years').then((m) => m.SchoolAcademicYearsComponent),
            title: 'Учебни години — EduNova',
          },
          {
            path: 'system',
            loadComponent: () =>
              import('./features/system-status/system-status').then((m) => m.SystemStatusComponent),
            title: 'Състояние — EduNova',
          },
        ],
      },

      {
        path: 'profile',
        loadComponent: () => import('./features/profile/profile').then((m) => m.ProfileComponent),
        title: 'Профил — EduNova',
      },

      {
        path: 'announcements',
        loadComponent: () =>
          import('./features/communication/announcements').then((m) => m.AnnouncementsComponent),
        title: 'Съобщения — EduNova',
      },

      {
        path: 'announcements/:announcementId',
        loadComponent: () =>
          import('./features/communication/announcement-detail').then(
            (m) => m.AnnouncementDetailComponent,
          ),
        title: 'Съобщение — EduNova',
      },

      {
        path: 'settings',
        loadComponent: () =>
          import('./features/settings/settings').then((m) => m.SettingsComponent),
        title: 'Настройки — EduNova',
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
