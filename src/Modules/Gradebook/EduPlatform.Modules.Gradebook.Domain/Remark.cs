using EduPlatform.BuildingBlocks.Domain;

namespace EduPlatform.Modules.Gradebook.Domain;

public enum RemarkKind
{
    Praise = 1,
    Warning = 2,
}

public sealed class Remark : AggregateRoot
{
    public const int MaxTextLength = 600;

    private Remark(
        Guid id,
        Guid studentUserId,
        Guid teachingAssignmentId,
        RemarkKind kind,
        string text,
        Guid teacherUserId)
        : base(id)
    {
        StudentUserId = studentUserId;
        TeachingAssignmentId = teachingAssignmentId;
        Kind = kind;
        Text = text;
        TeacherUserId = teacherUserId;
        GivenAt = DateTimeOffset.UtcNow;
    }

    private Remark() { }

    public Guid StudentUserId { get; private set; }

    public Guid TeachingAssignmentId { get; private set; }

    public RemarkKind Kind { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public Guid TeacherUserId { get; private set; }

    public DateTimeOffset GivenAt { get; private set; }

    public static Remark Write(
        Guid studentUserId,
        Guid teachingAssignmentId,
        RemarkKind kind,
        string text,
        Guid teacherUserId)
    {
        if (studentUserId == Guid.Empty)
        {
            throw new DomainException("A student is required.");
        }

        if (teachingAssignmentId == Guid.Empty)
        {
            throw new DomainException("A teaching assignment is required.");
        }

        if (teacherUserId == Guid.Empty)
        {
            throw new DomainException("A teacher is required.");
        }

        if (!Enum.IsDefined(kind))
        {
            throw new DomainException("Unknown remark kind.");
        }

        var trimmed = text?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException("A remark must say what it is about.");
        }

        if (trimmed.Length > MaxTextLength)
        {
            throw new DomainException($"A remark must not exceed {MaxTextLength} characters.");
        }

        return new Remark(
            Guid.CreateVersion7(),
            studentUserId,
            teachingAssignmentId,
            kind,
            trimmed,
            teacherUserId);
    }

    public void EnsureMayDelete(Guid requesterUserId, string requesterRole)
    {
        if (string.Equals(requesterRole, "Admin", StringComparison.Ordinal))
        {
            return;
        }

        if (requesterUserId != TeacherUserId)
        {
            throw new ForbiddenException("Only the teacher who wrote it may delete a remark.");
        }
    }
}
