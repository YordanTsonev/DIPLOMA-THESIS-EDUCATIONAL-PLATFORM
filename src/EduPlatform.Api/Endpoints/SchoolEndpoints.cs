using EduPlatform.Api.Authorization;
using EduPlatform.Modules.Identity.Application.Abstractions;
using EduPlatform.Modules.Identity.Domain;
using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.Modules.SchoolStructure.Application.UseCases;
using EduPlatform.Modules.SchoolStructure.Contracts;
using EduPlatform.Modules.SchoolStructure.Domain;

namespace EduPlatform.Api.Endpoints;

internal static class SchoolEndpoints
{
    public static IEndpointRouteBuilder MapSchoolEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapAcademicYears(endpoints);
        MapSubjects(endpoints);
        MapClasses(endpoints);
        MapAssignments(endpoints);
        MapSchedule(endpoints);
        MapCalendar(endpoints);
        MapGuardians(endpoints);
        return endpoints;
    }

    private static void MapAcademicYears(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/academic-years")
            .WithTags("School structure")
            .RequireAuthorization();

        group.MapGet("/", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.QueryAsync(new ListAcademicYearsQuery(), cancellationToken)))
            .WithName("ListAcademicYears")
            .Produces<IReadOnlyList<AcademicYearDto>>();

        group.MapPost("/", async (
                CreateAcademicYearRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var created = await dispatcher.SendAsync(
                    new CreateAcademicYearCommand(request.Name, request.StartsOn, request.EndsOn, request.MakeCurrent),
                    cancellationToken);

                return Results.Created($"/api/v1/academic-years/{created.Id}", created);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("CreateAcademicYear")
            .Produces<AcademicYearDto>(StatusCodes.Status201Created);

        group.MapPut("/{academicYearId:guid}/terms", async (
                Guid academicYearId,
                SetAcademicTermsRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.SendAsync(
                    new SetAcademicTermsCommand(
                        academicYearId,
                        request.FirstTermEndsOn,
                        request.SecondTermStartsOn),
                    cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("SetAcademicTerms")
            .Produces<AcademicYearDto>();
    }

    private static void MapSubjects(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/subjects")
            .WithTags("School structure")
            .RequireAuthorization();

        group.MapGet("/", async (
                bool? includeInactive,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.QueryAsync(
                    new ListSubjectsQuery(includeInactive ?? false), cancellationToken)))
            .WithName("ListSubjects")
            .Produces<IReadOnlyList<SubjectDto>>();

        group.MapPost("/", async (
                CreateSubjectRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var created = await dispatcher.SendAsync(
                    new CreateSubjectCommand(request.Name, request.Code), cancellationToken);

                return Results.Created($"/api/v1/subjects/{created.Id}", created);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("CreateSubject")
            .Produces<SubjectDto>(StatusCodes.Status201Created);

        group.MapPut("/{id:guid}/active", async (
                Guid id,
                SetActiveRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.SendAsync(
                    new SetSubjectActiveCommand(id, request.IsActive), cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("SetSubjectActive")
            .Produces<SubjectDto>();
    }

    private static void MapClasses(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/classes")
            .WithTags("School structure")
            .RequireAuthorization();

        group.MapGet("/", async (
                Guid? academicYearId,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                return Results.Ok(await dispatcher.QueryAsync(
                    new ListClassesQuery(academicYearId, userId, currentUser.Role?.ToString() ?? string.Empty),
                    cancellationToken));
            })
            .WithName("ListClasses")
            .Produces<IReadOnlyList<SchoolClassDto>>();

        group.MapGet("/{id:guid}/students", async (
                Guid id,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                return Results.Ok(await dispatcher.QueryAsync(
                    new GetClassStudentsQuery(id, userId, currentUser.Role?.ToString() ?? string.Empty),
                    cancellationToken));
            })
            .RequireAuthorization(AuthorizationPolicies.TeacherOrAdmin)
            .WithName("ListClassStudents")
            .Produces<IReadOnlyList<ClassStudentDto>>();

        group.MapPost("/", async (
                CreateClassRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var created = await dispatcher.SendAsync(
                    new CreateClassCommand(
                        request.AcademicYearId, request.Grade, request.Section, request.HomeroomTeacherId),
                    cancellationToken);

                return Results.Created($"/api/v1/classes/{created.Id}", created);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("CreateClass")
            .Produces<SchoolClassDto>(StatusCodes.Status201Created);

        group.MapPut("/{id:guid}/homeroom-teacher", async (
                Guid id,
                AssignHomeroomTeacherRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.SendAsync(
                    new AssignHomeroomTeacherCommand(id, request.TeacherUserId), cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("AssignHomeroomTeacher")
            .Produces<SchoolClassDto>();

        group.MapPost("/{id:guid}/students", async (
                Guid id,
                EnrollStudentRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                await dispatcher.SendAsync(new EnrollStudentCommand(id, request.StudentUserId), cancellationToken);
                return Results.NoContent();
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("EnrollStudent")
            .Produces(StatusCodes.Status204NoContent);

        group.MapDelete("/{id:guid}/students/{studentUserId:guid}", async (
                Guid id,
                Guid studentUserId,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                await dispatcher.SendAsync(new WithdrawStudentCommand(id, studentUserId), cancellationToken);
                return Results.NoContent();
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("WithdrawStudent")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static void MapAssignments(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/teaching-assignments")
            .WithTags("School structure")
            .RequireAuthorization();

        group.MapGet("/", async (
                Guid? schoolClassId,
                Guid? teacherUserId,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var owner = role is UserRole.Teacher ? userId : teacherUserId;

                return Results.Ok(await dispatcher.QueryAsync(
                    new ListAssignmentsQuery(schoolClassId, owner), cancellationToken));
            })
            .WithName("ListTeachingAssignments")
            .Produces<IReadOnlyList<TeachingAssignmentDto>>();

        group.MapPost("/", async (
                CreateAssignmentRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var created = await dispatcher.SendAsync(
                    new CreateAssignmentCommand(
                        request.TeacherUserId, request.SubjectId, request.SchoolClassId, request.WeeklyHours),
                    cancellationToken);

                return Results.Created($"/api/v1/teaching-assignments/{created.Id}", created);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("CreateTeachingAssignment")
            .Produces<TeachingAssignmentDto>(StatusCodes.Status201Created);
    }

    private static void MapSchedule(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/schedule")
            .WithTags("School structure")
            .RequireAuthorization();

        group.MapGet("/me", async (
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var schedule = await dispatcher.QueryAsync(
                    new GetMyScheduleQuery(userId, role.ToString()), cancellationToken);

                return Results.Ok(schedule);
            })
            .WithName("GetMySchedule")
            .Produces<IReadOnlyList<ScheduleSlotDto>>();

        group.MapGet("/", async (
                Guid? schoolClassId,
                Guid? teacherUserId,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.QueryAsync(
                    new GetScheduleQuery(schoolClassId, teacherUserId), cancellationToken)))
            .WithName("GetSchedule")
            .Produces<IReadOnlyList<ScheduleSlotDto>>();

        group.MapPost("/", async (
                AddScheduleSlotRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                var created = await dispatcher.SendAsync(
                    new AddScheduleSlotCommand(
                        request.TeachingAssignmentId, request.DayOfWeek, request.Period, request.Room),
                    cancellationToken);

                return Results.Created($"/api/v1/schedule/{created.Id}", created);
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("AddScheduleSlot")
            .Produces<ScheduleSlotDto>(StatusCodes.Status201Created);

        group.MapPost("/fill", async (
                FillScheduleRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.SendAsync(
                    new FillScheduleCommand(request.SchoolClassId), cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("FillSchedule")
            .Produces<IReadOnlyList<ScheduleSlotDto>>();

        group.MapPut("/{id:guid}", async (
                Guid id,
                MoveScheduleSlotRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.SendAsync(
                    new MoveScheduleSlotCommand(id, request.DayOfWeek, request.Period), cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("MoveScheduleSlot")
            .Produces<IReadOnlyList<ScheduleSlotDto>>();

        group.MapDelete("/{id:guid}", async (
                Guid id,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                await dispatcher.SendAsync(new RemoveScheduleSlotCommand(id), cancellationToken);
                return Results.NoContent();
            })
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("RemoveScheduleSlot")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static void MapCalendar(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/calendar")
            .WithTags("School structure")
            .RequireAuthorization();

        group.MapGet("/", async (
                DateOnly? from,
                DateOnly? to,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var rangeStart = from ?? new DateOnly(today.Year, today.Month, 1);
                var rangeEnd = to ?? rangeStart.AddMonths(1).AddDays(-1);

                var events = await dispatcher.QueryAsync(
                    new GetMyCalendarQuery(userId, role.ToString(), rangeStart, rangeEnd), cancellationToken);

                if (role == UserRole.Student)
                {
                    var deadlines = await StudentDeadlines.ForStudentAsync(
                        dispatcher, userId, rangeStart, rangeEnd, cancellationToken);

                    return Results.Ok(events.Concat(deadlines).ToList());
                }

                return Results.Ok(events);
            })
            .WithName("GetMyCalendar")
            .WithSummary("Events visible to the signed-in user for a date range.")
            .Produces<IReadOnlyList<CalendarEventDto>>();

        group.MapGet("/notes", async (
                DateOnly? from,
                DateOnly? to,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var rangeStart = from ?? new DateOnly(today.Year, today.Month, 1);
                var rangeEnd = to ?? rangeStart.AddMonths(1).AddDays(-1);

                return Results.Ok(await dispatcher.QueryAsync(
                    new GetMyCalendarNotesQuery(userId, rangeStart, rangeEnd), cancellationToken));
            })
            .WithName("GetMyCalendarNotes")
            .WithSummary("Personal notes of the signed-in user for a date range.")
            .Produces<IReadOnlyList<CalendarNoteDto>>();

        group.MapPut("/notes", async (
                SaveCalendarNoteRequest request,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                return Results.Ok(await dispatcher.SendAsync(
                    new SaveCalendarNoteCommand(userId, request.Date, request.Text), cancellationToken));
            })
            .WithName("SaveCalendarNote")
            .Produces<CalendarNoteDto>();

        group.MapDelete("/notes/{noteId:guid}", async (
                Guid noteId,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                await dispatcher.SendAsync(new DeleteCalendarNoteCommand(userId, noteId), cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeleteCalendarNote")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost("/", async (
                CreateCalendarEventRequest request,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                var created = await dispatcher.SendAsync(
                    new CreateCalendarEventCommand(
                        request.Type,
                        request.Title,
                        request.StartsOn,
                        request.EndsOn,
                        userId,
                        role.ToString(),
                        request.SchoolClassId,
                        request.SubjectId,
                        request.Period,
                        request.Description),
                    cancellationToken);

                return Results.Created($"/api/v1/calendar/{created.Id}", created);
            })
            .RequireAuthorization(AuthorizationPolicies.TeacherOrAdmin)
            .WithName("CreateCalendarEvent")
            .Produces<CalendarEventDto>(StatusCodes.Status201Created);

        group.MapDelete("/{id:guid}", async (
                Guid id,
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId || currentUser.Role is not { } role)
                {
                    return Results.Unauthorized();
                }

                await dispatcher.SendAsync(
                    new DeleteCalendarEventCommand(id, userId, role.ToString()), cancellationToken);

                return Results.NoContent();
            })
            .RequireAuthorization(AuthorizationPolicies.TeacherOrAdmin)
            .WithName("DeleteCalendarEvent")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static void MapGuardians(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/guardians")
            .WithTags("School structure")
            .RequireAuthorization();

        group.MapGet("/me/children", async (
                ICurrentUser currentUser,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is not { } userId)
                {
                    return Results.Unauthorized();
                }

                return Results.Ok(await dispatcher.QueryAsync(
                    new ListChildrenQuery(userId), cancellationToken));
            })
            .WithName("ListMyChildren")
            .Produces<IReadOnlyList<ChildDto>>();

        group.MapGet("/{parentUserId:guid}/children", async (
                Guid parentUserId,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.QueryAsync(
                    new ListChildrenQuery(parentUserId), cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("ListChildrenOfParent")
            .Produces<IReadOnlyList<ChildDto>>();

        group.MapPost("/{parentUserId:guid}/children", async (
                Guid parentUserId,
                LinkChildRequest request,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.SendAsync(
                    new LinkChildCommand(parentUserId, request.StudentUserId), cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("LinkChildToParent")
            .Produces<IReadOnlyList<ChildDto>>();

        group.MapDelete("/{parentUserId:guid}/children/{studentUserId:guid}", async (
                Guid parentUserId,
                Guid studentUserId,
                IDispatcher dispatcher,
                CancellationToken cancellationToken) =>
                Results.Ok(await dispatcher.SendAsync(
                    new UnlinkChildCommand(parentUserId, studentUserId), cancellationToken)))
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithName("UnlinkChildFromParent")
            .Produces<IReadOnlyList<ChildDto>>();
    }
}

internal sealed record LinkChildRequest(Guid StudentUserId);

internal sealed record SaveCalendarNoteRequest(DateOnly Date, string Text);

internal sealed record CreateCalendarEventRequest(
    CalendarEventType Type,
    string Title,
    DateOnly StartsOn,
    DateOnly? EndsOn,
    Guid? SchoolClassId,
    Guid? SubjectId,
    int? Period,
    string? Description);

internal sealed record AddScheduleSlotRequest(
    Guid TeachingAssignmentId,
    DayOfWeek DayOfWeek,
    int Period,
    string? Room);

internal sealed record CreateAcademicYearRequest(string Name, DateOnly StartsOn, DateOnly EndsOn, bool MakeCurrent);

internal sealed record SetAcademicTermsRequest(DateOnly FirstTermEndsOn, DateOnly SecondTermStartsOn);

internal sealed record CreateSubjectRequest(string Name, string Code);

internal sealed record CreateClassRequest(Guid AcademicYearId, int Grade, string Section, Guid? HomeroomTeacherId);

internal sealed record AssignHomeroomTeacherRequest(Guid? TeacherUserId);

internal sealed record EnrollStudentRequest(Guid StudentUserId);

internal sealed record CreateAssignmentRequest(
    Guid TeacherUserId,
    Guid SubjectId,
    Guid SchoolClassId,
    int WeeklyHours);
internal sealed record FillScheduleRequest(Guid SchoolClassId);

internal sealed record MoveScheduleSlotRequest(DayOfWeek DayOfWeek, int Period);
