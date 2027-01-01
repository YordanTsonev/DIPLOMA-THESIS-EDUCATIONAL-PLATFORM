using EduPlatform.BuildingBlocks.Application.Messaging;
using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.SchoolStructure.Application.Abstractions;
using EduPlatform.Modules.SchoolStructure.Contracts;
using EduPlatform.Modules.SchoolStructure.Domain;
using FluentValidation;

namespace EduPlatform.Modules.SchoolStructure.Application.UseCases;

public sealed record GetMyCalendarNotesQuery(Guid UserId, DateOnly From, DateOnly To)
    : IQuery<IReadOnlyList<CalendarNoteDto>>;

internal sealed class GetMyCalendarNotesValidator : AbstractValidator<GetMyCalendarNotesQuery>
{
    public GetMyCalendarNotesValidator()
    {
        RuleFor(query => query.To).GreaterThanOrEqualTo(query => query.From);

        RuleFor(query => query)
            .Must(query => query.To.DayNumber - query.From.DayNumber <= 366)
            .WithMessage("A calendar range cannot span more than a year.");
    }
}

internal sealed class GetMyCalendarNotesHandler(ISchoolStructureReadStore store)
    : IQueryHandler<GetMyCalendarNotesQuery, IReadOnlyList<CalendarNoteDto>>
{
    public Task<IReadOnlyList<CalendarNoteDto>> HandleAsync(
        GetMyCalendarNotesQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return store.ListCalendarNotesAsync(query.UserId, query.From, query.To, cancellationToken);
    }
}

public sealed record SaveCalendarNoteCommand(Guid UserId, DateOnly Date, string Text)
    : ICommand<CalendarNoteDto>;

internal sealed class SaveCalendarNoteValidator : AbstractValidator<SaveCalendarNoteCommand>
{
    public SaveCalendarNoteValidator()
    {
        RuleFor(command => command.Text).NotEmpty().MaximumLength(CalendarNote.MaxTextLength);
    }
}

internal sealed class SaveCalendarNoteHandler(ISchoolStructureRepository repository)
    : ICommandHandler<SaveCalendarNoteCommand, CalendarNoteDto>
{
    public async Task<CalendarNoteDto> HandleAsync(
        SaveCalendarNoteCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var note = await repository
            .FindCalendarNoteForDayAsync(command.UserId, command.Date, cancellationToken)
            .ConfigureAwait(false);

        if (note is null)
        {
            note = CalendarNote.Create(command.UserId, command.Date, command.Text);
            repository.AddCalendarNote(note);
        }
        else
        {
            note.Rewrite(command.Text);
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new CalendarNoteDto(note.Id, note.Date, note.Text, note.UpdatedAt);
    }
}

public sealed record DeleteCalendarNoteCommand(Guid UserId, Guid NoteId) : ICommand;

internal sealed class DeleteCalendarNoteHandler(ISchoolStructureRepository repository)
    : CommandHandler<DeleteCalendarNoteCommand>
{
    protected override async Task HandleCoreAsync(
        DeleteCalendarNoteCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var note = await repository
            .FindCalendarNoteAsync(command.NoteId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new DomainException("Note not found.");

        if (!note.BelongsTo(command.UserId))
        {
            throw new ForbiddenException("This note belongs to someone else.");
        }

        repository.RemoveCalendarNote(note);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
