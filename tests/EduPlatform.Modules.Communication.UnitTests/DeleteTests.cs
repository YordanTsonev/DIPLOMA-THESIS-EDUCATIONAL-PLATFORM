using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Communication.Domain;
using Shouldly;

namespace EduPlatform.Modules.Communication.UnitTests;

public sealed class DeleteTests
{
    private static readonly Guid Teacher = Guid.CreateVersion7();
    private static readonly Guid Student = Guid.CreateVersion7();

    private static Announcement Published() =>
        Announcement.ForSchool(Teacher, "Мария Петрова", "Екскурзия", "Тръгваме в 7 часа.");

    [Fact]
    public void The_author_may_delete_the_announcement()
    {
        var announcement = Published();

        var deleting = () => announcement.EnsureMayDelete(Teacher);

        deleting.ShouldNotThrow();
    }

    [Fact]
    public void Someone_else_may_not_delete_the_announcement()
    {
        var announcement = Published();

        var deleting = () => announcement.EnsureMayDelete(Student);

        deleting.ShouldThrow<ForbiddenException>();
    }

    [Fact]
    public void The_writer_may_delete_their_reply()
    {
        var announcement = Published();
        var reply = announcement.Reply(Student, "Георги Димитров", "Въпрос.");

        announcement.RemoveReply(reply.Id, Student);

        announcement.Replies.ShouldBeEmpty();
    }

    [Fact]
    public void Someone_else_may_not_delete_a_reply()
    {
        var announcement = Published();
        var reply = announcement.Reply(Student, "Георги Димитров", "Въпрос.");

        var deleting = () => announcement.RemoveReply(reply.Id, Teacher);

        deleting.ShouldThrow<ForbiddenException>();
        announcement.Replies.Count.ShouldBe(1);
    }

    [Fact]
    public void Deleting_a_reply_leaves_the_others()
    {
        var announcement = Published();
        var first = announcement.Reply(Student, "Георги Димитров", "Първи.");
        announcement.Reply(Student, "Георги Димитров", "Втори.");

        announcement.RemoveReply(first.Id, Student);

        announcement.Replies.Select(reply => reply.Body).ShouldBe(["Втори."]);
    }

    [Fact]
    public void Deleting_a_reply_that_is_gone_is_rejected()
    {
        var announcement = Published();

        var deleting = () => announcement.RemoveReply(Guid.CreateVersion7(), Student);

        deleting.ShouldThrow<DomainException>();
    }
}
