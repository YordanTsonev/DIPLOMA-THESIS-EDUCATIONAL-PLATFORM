using System.ComponentModel;
using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Assessment.Application.UseCases;
using EduPlatform.Modules.Content.Application.UseCases;
using EduPlatform.Modules.Gradebook.Application.UseCases;
using EduPlatform.Modules.Homework.Application.UseCases;
using EduPlatform.Modules.Identity.Application.Abstractions;
using EduPlatform.Modules.Identity.Application.Users;
using EduPlatform.Modules.Identity.Domain;
using EduPlatform.Modules.SchoolStructure.Application.UseCases;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace EduPlatform.Api.Mcp;

[McpServerToolType]
internal sealed class EduPlatformTools(IDispatcher dispatcher, ICurrentUser currentUser)
{
    [McpServerTool(Name = "whoami")]
    [Description("The signed-in user behind the access key: name, e-mail and role.")]
    public async Task<object> WhoAmIAsync(CancellationToken cancellationToken)
    {
        return await GuardedAsync(async () =>
        {
            RequireUser();
            return await dispatcher.QueryAsync(new GetCurrentUserQuery(), cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    [McpServerTool(Name = "my_grades")]
    [Description("The caller's own grades and absences, by subject. Students only.")]
    public async Task<object> MyGradesAsync(CancellationToken cancellationToken)
    {
        return await GuardedAsync(async () =>
        {
            var (userId, role) = RequireUser();
            Require(role is UserRole.Student, "Only a student has a report of their own.");

            return await dispatcher.QueryAsync(
                new GetStudentReportQuery(userId, userId, role.ToString()), cancellationToken)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    [McpServerTool(Name = "my_homework")]
    [Description("The caller's homework with its due dates and submission state. Students only.")]
    public async Task<object> MyHomeworkAsync(CancellationToken cancellationToken)
    {
        return await GuardedAsync(async () =>
        {
            var (userId, role) = RequireUser();
            Require(role is UserRole.Student, "Only a student has homework of their own.");

            return await dispatcher.QueryAsync(new ListMyHomeworkQuery(userId), cancellationToken)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    [McpServerTool(Name = "my_exams")]
    [Description("The online tests open to the caller and their results. Students only.")]
    public async Task<object> MyExamsAsync(CancellationToken cancellationToken)
    {
        return await GuardedAsync(async () =>
        {
            var (userId, role) = RequireUser();
            Require(role is UserRole.Student, "Only a student has tests of their own.");

            return await dispatcher.QueryAsync(new ListMyExamsQuery(userId), cancellationToken)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    [McpServerTool(Name = "my_timetable")]
    [Description("The caller's weekly timetable: day, period, subject, class and room.")]
    public async Task<object> MyTimetableAsync(CancellationToken cancellationToken)
    {
        return await GuardedAsync(async () =>
        {
            var (userId, role) = RequireUser();
            return await dispatcher.QueryAsync(
                new GetMyScheduleQuery(userId, role.ToString()), cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    [McpServerTool(Name = "my_calendar")]
    [Description("Calendar entries the caller may see between two dates, written as yyyy-MM-dd.")]
    public async Task<object> MyCalendarAsync(
        CancellationToken cancellationToken,
        [Description("First day, yyyy-MM-dd. Defaults to today.")] string? from = null,
        [Description("Last day, yyyy-MM-dd. Defaults to 30 days after the first.")] string? to = null)
    {
        return await GuardedAsync(async () =>
        {
            var (userId, role) = RequireUser();
            var start = ParseDay(from, DateOnly.FromDateTime(DateTime.UtcNow));
            var end = ParseDay(to, start.AddDays(30));

            Require(end >= start, "The last day must not precede the first.");

            return await dispatcher.QueryAsync(
                new GetMyCalendarQuery(userId, role.ToString(), start, end), cancellationToken)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    [McpServerTool(Name = "my_classes")]
    [Description("The classes the caller belongs to or teaches.")]
    public async Task<object> MyClassesAsync(CancellationToken cancellationToken)
    {
        return await GuardedAsync(async () =>
        {
            var (userId, role) = RequireUser();
            return await dispatcher.QueryAsync(
                new ListClassesQuery(null, userId, role.ToString()), cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    [McpServerTool(Name = "my_materials")]
    [Description("The teaching materials the caller may open, with their titles and subjects.")]
    public async Task<object> MyMaterialsAsync(CancellationToken cancellationToken)
    {
        return await GuardedAsync(async () =>
        {
            var (userId, role) = RequireUser();
            return await dispatcher.QueryAsync(
                new ListMaterialsQuery(userId, role.ToString()), cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    [McpServerTool(Name = "my_children")]
    [Description("The children linked to the caller. Parents only.")]
    public async Task<object> MyChildrenAsync(CancellationToken cancellationToken)
    {
        return await GuardedAsync(async () =>
        {
            var (userId, role) = RequireUser();
            Require(role is UserRole.Parent, "Only a parent has children linked to them.");

            return await dispatcher.QueryAsync(new ListChildrenQuery(userId), cancellationToken)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    [McpServerTool(Name = "child_grades")]
    [Description("The grades and absences of one child. Parents only; pass an id from my_children.")]
    public async Task<object> ChildGradesAsync(
        [Description("The child's user id, as my_children reports it.")] Guid childUserId,
        CancellationToken cancellationToken)
    {
        return await GuardedAsync(async () =>
        {
            var (userId, role) = RequireUser();
            Require(role is UserRole.Parent, "Only a parent may read a child's report.");

            return await dispatcher.QueryAsync(
                new GetStudentReportQuery(childUserId, userId, role.ToString()), cancellationToken)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private static async Task<object> GuardedAsync(Func<Task<object>> work)
    {
        try
        {
            return await work().ConfigureAwait(false);
        }
        catch (ForbiddenException exception)
        {
            throw new McpException(exception.Message);
        }
        catch (DomainException exception)
        {
            throw new McpException(exception.Message);
        }
    }

    private static DateOnly ParseDay(string? value, DateOnly fallback) =>
        string.IsNullOrWhiteSpace(value)
            ? fallback
            : DateOnly.TryParse(value, out var parsed)
                ? parsed
                : throw new DomainException($"'{value}' is not a date written as yyyy-MM-dd.");

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new ForbiddenException(message);
        }
    }

    private (Guid UserId, UserRole Role) RequireUser() =>
        currentUser.UserId is { } userId && currentUser.Role is { } role
            ? (userId, role)
            : throw new ForbiddenException("This access key no longer identifies a user.");
}
