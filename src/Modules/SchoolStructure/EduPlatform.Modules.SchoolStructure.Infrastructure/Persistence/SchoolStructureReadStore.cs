using System.Linq.Expressions;
using EduPlatform.Modules.Identity.Contracts;
using EduPlatform.Modules.SchoolStructure.Application.Abstractions;
using EduPlatform.Modules.SchoolStructure.Contracts;
using EduPlatform.Modules.SchoolStructure.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduPlatform.Modules.SchoolStructure.Infrastructure.Persistence;

internal sealed class SchoolStructureReadStore(SchoolStructureDbContext dbContext, IUserDirectory users)
    : ISchoolStructureReadStore, ISchoolDirectory
{
    public async Task<IReadOnlyList<AcademicYearDto>> ListAcademicYearsAsync(
        CancellationToken cancellationToken = default) =>
        await dbContext.AcademicYears
            .AsNoTracking()
            .OrderByDescending(year => year.StartsOn)
            .Select(year => new AcademicYearDto(
                year.Id,
                year.Name,
                year.StartsOn,
                year.EndsOn,
                year.IsCurrent,
                year.FirstTermEndsOn,
                year.SecondTermStartsOn))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<SubjectDto>> ListSubjectsAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Subjects.AsNoTracking();

        if (!includeInactive)
        {
            query = query.Where(subject => subject.IsActive);
        }

        return await query
            .OrderBy(subject => subject.Name)
            .Select(subject => new SubjectDto(subject.Id, subject.Name, subject.Code, subject.IsActive))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<SchoolClassDto>> ListClassesAsync(
        Guid? academicYearId,
        CancellationToken cancellationToken = default)
    {
        var classes = dbContext.SchoolClasses.AsNoTracking();

        if (academicYearId is { } yearId)
        {
            classes = classes.Where(schoolClass => schoolClass.AcademicYearId == yearId);
        }

        var rows = await classes
            .OrderBy(schoolClass => schoolClass.Grade)
            .ThenBy(schoolClass => schoolClass.Section)
            .Join(
                dbContext.AcademicYears.AsNoTracking(),
                schoolClass => schoolClass.AcademicYearId,
                year => year.Id,
                (schoolClass, year) => new
                {
                    schoolClass.Id,
                    schoolClass.AcademicYearId,
                    AcademicYearName = year.Name,
                    schoolClass.Grade,
                    schoolClass.Section,
                    schoolClass.HomeroomTeacherId,
                    StudentCount = schoolClass.Enrollments.Count(enrollment => enrollment.WithdrawnAt == null),
                })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var teacherNames = await ResolveNamesAsync(
            rows.Where(row => row.HomeroomTeacherId is not null).Select(row => row.HomeroomTeacherId!.Value),
            cancellationToken).ConfigureAwait(false);

        return rows.Select(row => new SchoolClassDto(
            row.Id,
            row.AcademicYearId,
            row.AcademicYearName,
            row.Grade,
            row.Section,
            row.Grade + row.Section,
            row.HomeroomTeacherId,
            row.HomeroomTeacherId is { } id && teacherNames.TryGetValue(id, out var name) ? name : null,
            row.StudentCount)).ToList();
    }

    public async Task<Guid?> FindHomeroomTeacherOfClassAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default) =>
        await dbContext.SchoolClasses
            .AsNoTracking()
            .Where(schoolClass => schoolClass.Id == schoolClassId)
            .Select(schoolClass => schoolClass.HomeroomTeacherId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<SchoolClassDto>> ListHomeroomClassesOfTeacherAsync(
        Guid teacherUserId,
        CancellationToken cancellationToken = default)
    {
        var currentYearId = await dbContext.AcademicYears
            .AsNoTracking()
            .Where(year => year.IsCurrent)
            .Select(year => (Guid?)year.Id)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (currentYearId is not { } yearId)
        {
            return [];
        }

        var classes = await ListClassesAsync(yearId, cancellationToken).ConfigureAwait(false);

        return [.. classes.Where(schoolClass => schoolClass.HomeroomTeacherId == teacherUserId)];
    }

    public Task<IReadOnlyList<TeachingAssignmentDto>> ListAssignmentsOfClassAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default) =>
        ListAssignmentsAsync(schoolClassId, null, cancellationToken);

    public async Task<IReadOnlyList<Guid>?> ListVisibleClassIdsAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(role, "Admin", StringComparison.Ordinal))
        {
            return null;
        }

        if (string.Equals(role, "Teacher", StringComparison.Ordinal))
        {
            var taught = await dbContext.TeachingAssignments
                .AsNoTracking()
                .Where(assignment => assignment.TeacherUserId == userId)
                .Select(assignment => assignment.SchoolClassId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            var homeroom = await dbContext.SchoolClasses
                .AsNoTracking()
                .Where(schoolClass => schoolClass.HomeroomTeacherId == userId)
                .Select(schoolClass => schoolClass.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            return [.. taught.Concat(homeroom).Distinct()];
        }

        if (string.Equals(role, "Student", StringComparison.Ordinal))
        {
            var own = await FindClassOfStudentAsync(userId, cancellationToken).ConfigureAwait(false);
            return own is { } id ? [id] : [];
        }

        if (string.Equals(role, "Parent", StringComparison.Ordinal))
        {
            var children = await ListChildrenAsync(userId, cancellationToken).ConfigureAwait(false);

            return [.. children
                .Where(child => child.SchoolClassId is not null)
                .Select(child => child.SchoolClassId!.Value)
                .Distinct()];
        }

        return [];
    }

    public async Task<SchoolClassDto?> FindClassAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var classes = await ListClassesAsync(null, cancellationToken).ConfigureAwait(false);
        return classes.SingleOrDefault(schoolClass => schoolClass.Id == id);
    }

    public async Task<IReadOnlyList<ClassStudentDto>> ListClassStudentsAsync(
        Guid schoolClassId,
        CancellationToken cancellationToken = default)
    {
        var enrollments = await dbContext.ClassEnrollments
            .AsNoTracking()
            .Where(enrollment => enrollment.SchoolClassId == schoolClassId && enrollment.WithdrawnAt == null)
            .Select(enrollment => new { enrollment.StudentUserId, enrollment.EnrolledAt })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (enrollments.Count == 0)
        {
            return [];
        }

        var students = await users
            .FindByIdsAsync(enrollments.Select(enrollment => enrollment.StudentUserId).ToList(), cancellationToken)
            .ConfigureAwait(false);

        var byId = students.ToDictionary(student => student.Id);

        return enrollments
            .Where(enrollment => byId.ContainsKey(enrollment.StudentUserId))
            .Select(enrollment => new ClassStudentDto(
                enrollment.StudentUserId,
                byId[enrollment.StudentUserId].FullName,
                byId[enrollment.StudentUserId].Email,
                enrollment.EnrolledAt))
            .OrderBy(student => student.FullName, StringComparer.CurrentCulture)
            .ToList();
    }

    public async Task<IReadOnlyList<TeachingAssignmentDto>> ListAssignmentsAsync(
        Guid? schoolClassId,
        Guid? teacherUserId,
        CancellationToken cancellationToken = default)
    {
        var assignments = dbContext.TeachingAssignments.AsNoTracking();

        if (schoolClassId is { } classId)
        {
            assignments = assignments.Where(assignment => assignment.SchoolClassId == classId);
        }

        if (teacherUserId is { } teacherId)
        {
            assignments = assignments.Where(assignment => assignment.TeacherUserId == teacherId);
        }

        var rows = await assignments
            .Join(
                dbContext.Subjects.AsNoTracking(),
                assignment => assignment.SubjectId,
                subject => subject.Id,
                (assignment, subject) => new { assignment, SubjectName = subject.Name })
            .Join(
                dbContext.SchoolClasses.AsNoTracking(),
                row => row.assignment.SchoolClassId,
                schoolClass => schoolClass.Id,
                (row, schoolClass) => new
                {
                    row.assignment.Id,
                    row.assignment.TeacherUserId,
                    row.assignment.SubjectId,
                    row.SubjectName,
                    row.assignment.SchoolClassId,
                    schoolClass.Grade,
                    schoolClass.Section,
                    row.assignment.WeeklyHours,
                })
            .OrderBy(row => row.Grade)
            .ThenBy(row => row.Section)
            .ThenBy(row => row.SubjectName)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var teacherNames = await ResolveNamesAsync(
            rows.Select(row => row.TeacherUserId), cancellationToken).ConfigureAwait(false);

        return rows.Select(row => new TeachingAssignmentDto(
            row.Id,
            row.TeacherUserId,
            teacherNames.TryGetValue(row.TeacherUserId, out var name) ? name : "-",
            row.SubjectId,
            row.SubjectName,
            row.SchoolClassId,
            row.Grade + row.Section,
            row.WeeklyHours)).ToList();
    }

    public async Task<IReadOnlyList<ScheduleSlotDto>> ListScheduleAsync(
        Guid? schoolClassId,
        Guid? teacherUserId,
        CancellationToken cancellationToken = default)
    {
        var slots = dbContext.ScheduleSlots.AsNoTracking();

        var rows = await slots
            .Join(
                dbContext.TeachingAssignments.AsNoTracking(),
                slot => slot.TeachingAssignmentId,
                assignment => assignment.Id,
                (slot, assignment) => new { slot, assignment })
            .Where(row => schoolClassId == null || row.assignment.SchoolClassId == schoolClassId)
            .Where(row => teacherUserId == null || row.assignment.TeacherUserId == teacherUserId)
            .Join(
                dbContext.Subjects.AsNoTracking(),
                row => row.assignment.SubjectId,
                subject => subject.Id,
                (row, subject) => new { row.slot, row.assignment, SubjectName = subject.Name })
            .Join(
                dbContext.SchoolClasses.AsNoTracking(),
                row => row.assignment.SchoolClassId,
                schoolClass => schoolClass.Id,
                (row, schoolClass) => new
                {
                    row.slot.Id,
                    row.slot.TeachingAssignmentId,
                    row.slot.DayOfWeek,
                    row.slot.Period,
                    row.slot.StartsAt,
                    row.slot.EndsAt,
                    row.slot.Room,
                    row.assignment.SubjectId,
                    row.SubjectName,
                    row.assignment.SchoolClassId,
                    schoolClass.Grade,
                    schoolClass.Section,
                    row.assignment.TeacherUserId,
                })
            .OrderBy(row => row.DayOfWeek)
            .ThenBy(row => row.Period)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var teacherNames = await ResolveNamesAsync(
            rows.Select(row => row.TeacherUserId), cancellationToken).ConfigureAwait(false);

        return rows.Select(row => new ScheduleSlotDto(
            row.Id,
            row.TeachingAssignmentId,
            row.DayOfWeek,
            row.Period,
            row.StartsAt,
            row.EndsAt,
            row.Room,
            row.SubjectId,
            row.SubjectName,
            row.SchoolClassId,
            row.Grade + row.Section,
            row.TeacherUserId,
            teacherNames.TryGetValue(row.TeacherUserId, out var name) ? name : "-")).ToList();
    }

    public async Task<Guid?> FindClassOfStudentAsync(
        Guid studentUserId,
        CancellationToken cancellationToken = default)
    {
        var enrollment = await dbContext.ClassEnrollments
            .AsNoTracking()
            .Where(item => item.StudentUserId == studentUserId && item.WithdrawnAt == null)
            .Select(item => new { item.SchoolClassId })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return enrollment?.SchoolClassId;
    }

    public async Task<IReadOnlyList<CalendarNoteDto>> ListCalendarNotesAsync(
        Guid ownerUserId,
        DateOnly rangeStart,
        DateOnly rangeEnd,
        CancellationToken cancellationToken = default) =>
        await dbContext.CalendarNotes
            .AsNoTracking()
            .Where(item => item.OwnerUserId == ownerUserId && item.Date >= rangeStart && item.Date <= rangeEnd)
            .OrderBy(item => item.Date)
            .Select(item => new CalendarNoteDto(item.Id, item.Date, item.Text, item.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<CalendarEventDto>> ListCalendarAsync(
        DateOnly rangeStart,
        DateOnly rangeEnd,
        Guid? schoolClassId,
        CancellationToken cancellationToken = default)
    {
        var events = dbContext.CalendarEvents
            .AsNoTracking()
            .Where(item => item.StartsOn <= rangeEnd && rangeStart <= item.EndsOn);

        if (schoolClassId is { } classId)
        {
            events = events.Where(item => item.SchoolClassId == null || item.SchoolClassId == classId);
        }

        var rows = await events
            .GroupJoin(
                dbContext.SchoolClasses.AsNoTracking(),
                item => item.SchoolClassId,
                schoolClass => (Guid?)schoolClass.Id,
                (item, classes) => new { item, classes })
            .SelectMany(
                row => row.classes.DefaultIfEmpty(),
                (row, schoolClass) => new { row.item, schoolClass })
            .GroupJoin(
                dbContext.Subjects.AsNoTracking(),
                row => row.item.SubjectId,
                subject => (Guid?)subject.Id,
                (row, subjects) => new { row.item, row.schoolClass, subjects })
            .SelectMany(
                row => row.subjects.DefaultIfEmpty(),
                (row, subject) => new
                {
                    row.item.Id,
                    row.item.Type,
                    row.item.Title,
                    row.item.Description,
                    row.item.StartsOn,
                    row.item.EndsOn,
                    row.item.SchoolClassId,
                    ClassGrade = row.schoolClass == null ? (int?)null : row.schoolClass.Grade,
                    ClassSection = row.schoolClass == null ? null : row.schoolClass.Section,
                    row.item.SubjectId,
                    SubjectName = subject == null ? null : subject.Name,
                    row.item.Period,
                })
            .OrderBy(row => row.StartsOn)
            .ThenBy(row => row.Period)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(row => new CalendarEventDto(
            row.Id,
            row.Type.ToString(),
            row.Title,
            row.Description,
            row.StartsOn,
            row.EndsOn,
            row.SchoolClassId,
            row.ClassGrade is null ? null : row.ClassGrade + row.ClassSection,
            row.SubjectId,
            row.SubjectName,
            row.Period,
            row.SchoolClassId is null)).ToList();
    }

    public async Task<IReadOnlyList<Guid>> ListClassesOfTeacherAsync(
        Guid teacherUserId,
        CancellationToken cancellationToken = default) =>
        await dbContext.TeachingAssignments
            .AsNoTracking()
            .Where(assignment => assignment.TeacherUserId == teacherUserId)
            .Select(assignment => assignment.SchoolClassId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<TeachingAssignmentDto>> ListAssignmentsForUserAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(role, "Teacher", StringComparison.Ordinal))
        {
            return await ListAssignmentsAsync(null, userId, cancellationToken).ConfigureAwait(false);
        }

        if (string.Equals(role, "Student", StringComparison.Ordinal))
        {
            var schoolClassId = await FindClassOfStudentAsync(userId, cancellationToken).ConfigureAwait(false);

            return schoolClassId is null
                ? []
                : await ListAssignmentsAsync(schoolClassId, null, cancellationToken).ConfigureAwait(false);
        }

        if (string.Equals(role, "Parent", StringComparison.Ordinal))
        {
            var children = await ListChildrenAsync(userId, cancellationToken).ConfigureAwait(false);

            var classes = children
                .Where(child => child.SchoolClassId is not null)
                .Select(child => child.SchoolClassId!.Value)
                .Distinct()
                .ToList();

            if (classes.Count == 0)
            {
                return [];
            }

            var all = new List<TeachingAssignmentDto>();

            foreach (var schoolClassId in classes)
            {
                all.AddRange(
                    await ListAssignmentsAsync(schoolClassId, null, cancellationToken).ConfigureAwait(false));
            }

            return all;
        }

        if (string.Equals(role, "Admin", StringComparison.Ordinal))
        {
            return await ListAssignmentsAsync(null, null, cancellationToken).ConfigureAwait(false);
        }

        return [];
    }

    public Task<IReadOnlyList<SubjectDto>> ListSubjectsAsync(CancellationToken cancellationToken = default) =>
        ListSubjectsAsync(includeInactive: false, cancellationToken);

    public async Task<IReadOnlyList<ChildDto>> ListChildrenAsync(
        Guid parentUserId,
        CancellationToken cancellationToken = default)
    {
        var studentIds = await dbContext.ParentChildren
            .AsNoTracking()
            .Where(link => link.ParentUserId == parentUserId)
            .Select(link => link.StudentUserId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (studentIds.Count == 0)
        {
            return [];
        }

        var people = await users.FindByIdsAsync(studentIds, cancellationToken).ConfigureAwait(false);
        var byId = people.ToDictionary(person => person.Id);
        var result = new List<ChildDto>(studentIds.Count);

        foreach (var studentId in studentIds)
        {
            if (!byId.TryGetValue(studentId, out var person))
            {
                continue;
            }

            var schoolClassId = await FindClassOfStudentAsync(studentId, cancellationToken).ConfigureAwait(false);

            string? className = null;

            if (schoolClassId is { } classId)
            {
                var schoolClass = await dbContext.SchoolClasses
                    .AsNoTracking()
                    .SingleOrDefaultAsync(item => item.Id == classId, cancellationToken)
                    .ConfigureAwait(false);

                className = schoolClass?.DisplayName;
            }

            result.Add(new ChildDto(studentId, person.FullName, person.Email, schoolClassId, className));
        }

        return result;
    }

    public async Task<TeachingAssignmentDto?> FindAssignmentAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var assignments = await ListAssignmentsAsync(null, null, cancellationToken).ConfigureAwait(false);
        return assignments.SingleOrDefault(item => item.Id == id);
    }

    public async Task<IReadOnlyList<int>> ListPeriodsOfAssignmentAsync(
        Guid teachingAssignmentId,
        DayOfWeek dayOfWeek,
        CancellationToken cancellationToken = default) =>
        await dbContext.ScheduleSlots
            .AsNoTracking()
            .Where(slot => slot.TeachingAssignmentId == teachingAssignmentId && slot.DayOfWeek == dayOfWeek)
            .Select(slot => slot.Period)
            .Distinct()
            .OrderBy(period => period)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    private async Task<Dictionary<Guid, string>> ResolveNamesAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken)
    {
        var distinct = userIds.Distinct().ToList();

        if (distinct.Count == 0)
        {
            return [];
        }

        var found = await users.FindByIdsAsync(distinct, cancellationToken).ConfigureAwait(false);
        return found.ToDictionary(user => user.Id, user => user.FullName);
    }

    public Task<IReadOnlyList<Guid>> ListStudentIdsOfGradeAsync(
        int grade,
        CancellationToken cancellationToken = default) =>
        ListEnrolledStudentIdsAsync(schoolClass => schoolClass.Grade == grade, cancellationToken);

    public Task<IReadOnlyList<Guid>> ListStudentIdsOfSchoolAsync(
        int fromGrade,
        CancellationToken cancellationToken = default) =>
        ListEnrolledStudentIdsAsync(schoolClass => schoolClass.Grade >= fromGrade, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListParentIdsOfStudentsAsync(
        IReadOnlyCollection<Guid> studentUserIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(studentUserIds);

        if (studentUserIds.Count == 0)
        {
            return [];
        }

        var students = studentUserIds.ToList();

        return await dbContext.ParentChildren
            .AsNoTracking()
            .Where(link => students.Contains(link.StudentUserId))
            .Select(link => link.ParentUserId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<Guid>> ListEnrolledStudentIdsAsync(
        Expression<Func<SchoolClass, bool>> matches,
        CancellationToken cancellationToken)
    {
        var currentYearId = await dbContext.AcademicYears
            .AsNoTracking()
            .Where(year => year.IsCurrent)
            .Select(year => year.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (currentYearId == Guid.Empty)
        {
            return [];
        }

        var classIds = await dbContext.SchoolClasses
            .AsNoTracking()
            .Where(schoolClass => schoolClass.AcademicYearId == currentYearId)
            .Where(matches)
            .Select(schoolClass => schoolClass.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (classIds.Count == 0)
        {
            return [];
        }

        return await dbContext.ClassEnrollments
            .AsNoTracking()
            .Where(enrollment => enrollment.WithdrawnAt == null && classIds.Contains(enrollment.SchoolClassId))
            .Select(enrollment => enrollment.StudentUserId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AcademicYearDto?> FindCurrentAcademicYearAsync(
        CancellationToken cancellationToken = default) =>
        await dbContext.AcademicYears
            .AsNoTracking()
            .Where(year => year.IsCurrent)
            .Select(year => new AcademicYearDto(
                year.Id,
                year.Name,
                year.StartsOn,
                year.EndsOn,
                year.IsCurrent,
                year.FirstTermEndsOn,
                year.SecondTermStartsOn))
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<int?> ResolveTermAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        var year = await dbContext.AcademicYears
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.StartsOn <= day && item.EndsOn >= day, cancellationToken)
            .ConfigureAwait(false);

        return year?.TermFor(day);
    }
}
