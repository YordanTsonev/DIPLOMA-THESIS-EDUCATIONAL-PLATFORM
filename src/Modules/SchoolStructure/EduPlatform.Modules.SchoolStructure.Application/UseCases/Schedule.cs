using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.SchoolStructure.Application.Abstractions;
using EduPlatform.Modules.SchoolStructure.Contracts;
using EduPlatform.Modules.SchoolStructure.Domain;
using FluentValidation;

namespace EduPlatform.Modules.SchoolStructure.Application.UseCases;

public sealed record GetScheduleQuery(Guid? SchoolClassId = null, Guid? TeacherUserId = null)
    : IQuery<IReadOnlyList<ScheduleSlotDto>>;

internal sealed class GetScheduleHandler(ISchoolStructureReadStore store)
    : IQueryHandler<GetScheduleQuery, IReadOnlyList<ScheduleSlotDto>>
{
    public Task<IReadOnlyList<ScheduleSlotDto>> HandleAsync(
        GetScheduleQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return store.ListScheduleAsync(query.SchoolClassId, query.TeacherUserId, cancellationToken);
    }
}

public sealed record GetMyScheduleQuery(Guid UserId, string Role) : IQuery<IReadOnlyList<ScheduleSlotDto>>;

internal sealed class GetMyScheduleHandler(ISchoolStructureReadStore store)
    : IQueryHandler<GetMyScheduleQuery, IReadOnlyList<ScheduleSlotDto>>
{
    public async Task<IReadOnlyList<ScheduleSlotDto>> HandleAsync(
        GetMyScheduleQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.Equals(query.Role, "Teacher", StringComparison.Ordinal))
        {
            return await store.ListScheduleAsync(null, query.UserId, cancellationToken).ConfigureAwait(false);
        }

        var schoolClassId = await store
            .FindClassOfStudentAsync(query.UserId, cancellationToken)
            .ConfigureAwait(false);

        return schoolClassId is null
            ? []
            : await store.ListScheduleAsync(schoolClassId, null, cancellationToken).ConfigureAwait(false);
    }
}

public sealed record AddScheduleSlotCommand(
    Guid TeachingAssignmentId,
    DayOfWeek DayOfWeek,
    int Period,
    string? Room) : ICommand<ScheduleSlotDto>;

internal sealed class AddScheduleSlotValidator : AbstractValidator<AddScheduleSlotCommand>
{
    public AddScheduleSlotValidator()
    {
        RuleFor(command => command.TeachingAssignmentId).NotEmpty();
        RuleFor(command => command.Period).InclusiveBetween(ScheduleSlot.MinPeriod, SchoolPeriods.Count);
        RuleFor(command => command.Room).MaximumLength(ScheduleSlot.MaxRoomLength);
    }
}

internal sealed class AddScheduleSlotHandler(
    ISchoolStructureRepository repository,
    ISchoolStructureReadStore store) : ICommandHandler<AddScheduleSlotCommand, ScheduleSlotDto>
{
    public async Task<ScheduleSlotDto> HandleAsync(
        AddScheduleSlotCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var assignment = await repository
            .FindAssignmentAsync(command.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Teaching assignment not found.");

        var (startsAt, endsAt) = SchoolPeriods.For(command.Period);

        var slot = ScheduleSlot.Create(
            command.TeachingAssignmentId, command.DayOfWeek, command.Period, startsAt, endsAt, command.Room);

        var classSlots = await repository
            .ListSlotsForClassAsync(assignment.SchoolClassId, cancellationToken)
            .ConfigureAwait(false);

        if (classSlots.Any(existing => existing.Overlaps(slot)))
        {
            throw new DomainException("This class already has a lesson at that time.");
        }

        var teacherSlots = await repository
            .ListSlotsForTeacherAsync(assignment.TeacherUserId, cancellationToken)
            .ConfigureAwait(false);

        if (teacherSlots.Any(existing => existing.Overlaps(slot)))
        {
            throw new DomainException("This teacher already has a lesson at that time.");
        }

        repository.AddSlot(slot);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var schedule = await store
            .ListScheduleAsync(assignment.SchoolClassId, null, cancellationToken)
            .ConfigureAwait(false);

        return schedule.Single(item => item.Id == slot.Id);
    }
}

public sealed record RemoveScheduleSlotCommand(Guid SlotId) : ICommand;

internal sealed class RemoveScheduleSlotHandler(ISchoolStructureRepository repository)
    : CommandHandler<RemoveScheduleSlotCommand>
{
    protected override async Task HandleCoreAsync(
        RemoveScheduleSlotCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var slot = await repository.FindSlotAsync(command.SlotId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Schedule slot not found.");

        repository.RemoveSlot(slot);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

public sealed record FillScheduleCommand(Guid SchoolClassId) : ICommand<IReadOnlyList<ScheduleSlotDto>>;

internal sealed class FillScheduleHandler(
    ISchoolStructureRepository repository,
    ISchoolStructureReadStore store) : ICommandHandler<FillScheduleCommand, IReadOnlyList<ScheduleSlotDto>>
{
    public async Task<IReadOnlyList<ScheduleSlotDto>> HandleAsync(
        FillScheduleCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var assignments = await repository
            .ListAssignmentsForClassAsync(command.SchoolClassId, cancellationToken)
            .ConfigureAwait(false);

        if (assignments.Count == 0)
        {
            throw new DomainException("This class has no subjects to place.");
        }

        var classSlots = await repository
            .ListSlotsForClassAsync(command.SchoolClassId, cancellationToken)
            .ConfigureAwait(false);

        var taken = classSlots
            .Select(slot => new Placement(slot.TeachingAssignmentId, slot.DayOfWeek, slot.Period))
            .ToList();

        var placedPerAssignment = taken
            .GroupBy(placement => placement.AssignmentId)
            .ToDictionary(group => group.Key, group => group.Count());

        var needs = assignments
            .Select(assignment => new LessonNeed(
                assignment.Id,
                assignment.TeacherUserId,
                assignment.WeeklyHours - placedPerAssignment.GetValueOrDefault(assignment.Id)))
            .ToList();

        var teacherBusy = new List<BusyCell>();

        foreach (var teacherUserId in assignments.Select(assignment => assignment.TeacherUserId).Distinct())
        {
            var slots = await repository
                .ListSlotsForTeacherAsync(teacherUserId, cancellationToken)
                .ConfigureAwait(false);

            teacherBusy.AddRange(slots
                .Select(slot => new BusyCell(teacherUserId, slot.DayOfWeek, slot.Period)));
        }

        foreach (var placement in SchedulePlanner.Fill(needs, taken, teacherBusy))
        {
            var (startsAt, endsAt) = SchoolPeriods.For(placement.Period);

            repository.AddSlot(ScheduleSlot.Create(
                placement.AssignmentId, placement.DayOfWeek, placement.Period, startsAt, endsAt));
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return await store
            .ListScheduleAsync(command.SchoolClassId, null, cancellationToken)
            .ConfigureAwait(false);
    }
}

public sealed record MoveScheduleSlotCommand(Guid SlotId, DayOfWeek DayOfWeek, int Period)
    : ICommand<IReadOnlyList<ScheduleSlotDto>>;

internal sealed class MoveScheduleSlotValidator : AbstractValidator<MoveScheduleSlotCommand>
{
    public MoveScheduleSlotValidator()
    {
        RuleFor(command => command.SlotId).NotEmpty();
        RuleFor(command => command.Period).InclusiveBetween(ScheduleSlot.MinPeriod, SchoolPeriods.Count);
    }
}

internal sealed class MoveScheduleSlotHandler(
    ISchoolStructureRepository repository,
    ISchoolStructureReadStore store) : ICommandHandler<MoveScheduleSlotCommand, IReadOnlyList<ScheduleSlotDto>>
{
    public async Task<IReadOnlyList<ScheduleSlotDto>> HandleAsync(
        MoveScheduleSlotCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var slot = await repository.FindSlotAsync(command.SlotId, cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException("Schedule slot not found.");

        var assignment = await repository
            .FindAssignmentAsync(slot.TeachingAssignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Teaching assignment not found.");

        var classSlots = await repository
            .ListSlotsForClassAsync(assignment.SchoolClassId, cancellationToken)
            .ConfigureAwait(false);

        var standingThere = classSlots.SingleOrDefault(other =>
            other.Id != slot.Id
            && other.DayOfWeek == command.DayOfWeek
            && other.Period == command.Period);

        if (standingThere?.TeachingAssignmentId == slot.TeachingAssignmentId)
        {
            return await store
                .ListScheduleAsync(assignment.SchoolClassId, null, cancellationToken)
                .ConfigureAwait(false);
        }

        var from = (slot.DayOfWeek, slot.Period);

        await EnsureTeacherIsFreeAsync(
            assignment.TeacherUserId, command.DayOfWeek, command.Period, [slot.Id, standingThere?.Id ?? Guid.Empty], cancellationToken)
            .ConfigureAwait(false);

        if (standingThere is not null)
        {
            var other = await repository
                .FindAssignmentAsync(standingThere.TeachingAssignmentId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new DomainException("Teaching assignment not found.");

            await EnsureTeacherIsFreeAsync(
                other.TeacherUserId, from.DayOfWeek, from.Period, [slot.Id, standingThere.Id], cancellationToken)
                .ConfigureAwait(false);

            Place(standingThere, from.DayOfWeek, from.Period);
        }

        Place(slot, command.DayOfWeek, command.Period);

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return await store
            .ListScheduleAsync(assignment.SchoolClassId, null, cancellationToken)
            .ConfigureAwait(false);
    }

    private static void Place(ScheduleSlot slot, DayOfWeek dayOfWeek, int period)
    {
        var (startsAt, endsAt) = SchoolPeriods.For(period);
        slot.Move(dayOfWeek, period, startsAt, endsAt);
    }

    private async Task EnsureTeacherIsFreeAsync(
        Guid teacherUserId,
        DayOfWeek dayOfWeek,
        int period,
        IReadOnlyCollection<Guid> ignore,
        CancellationToken cancellationToken)
    {
        var slots = await repository
            .ListSlotsForTeacherAsync(teacherUserId, cancellationToken)
            .ConfigureAwait(false);

        if (slots.Any(other =>
            !ignore.Contains(other.Id) && other.DayOfWeek == dayOfWeek && other.Period == period))
        {
            throw new DomainException("This teacher already has a lesson at that time.");
        }
    }
}
