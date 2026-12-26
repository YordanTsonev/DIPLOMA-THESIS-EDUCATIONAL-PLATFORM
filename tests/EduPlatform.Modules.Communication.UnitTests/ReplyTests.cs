using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Communication.Domain;
using Shouldly;

namespace EduPlatform.Modules.Communication.UnitTests;

public sealed class ReplyTests
{
    private static readonly Guid Teacher = Guid.CreateVersion7();
    private static readonly Guid Student = Guid.CreateVersion7();

    private static Announcement Published() =>
        Announcement.ForSchool(Teacher, "Мария Петрова", "Екскурзия", "Тръгваме в 7 часа.");

    [Fact]
    public void An_announcement_starts_without_replies()
    {
        Published().Replies.ShouldBeEmpty();
    }

    [Fact]
    public void A_reply_is_kept_on_the_announcement()
    {
        var announcement = Published();

        var reply = announcement.Reply(Student, "Георги Димитров", "Ще закъснея с 10 минути.");

        announcement.Replies.Count.ShouldBe(1);
        reply.AnnouncementId.ShouldBe(announcement.Id);
        reply.AuthorUserId.ShouldBe(Student);
        reply.AuthorName.ShouldBe("Георги Димитров");
        reply.Body.ShouldBe("Ще закъснея с 10 минути.");
    }

    [Fact]
    public void Replies_keep_their_order()
    {
        var announcement = Published();

        announcement.Reply(Student, "Георги Димитров", "Първи въпрос.");
        announcement.Reply(Student, "Георги Димитров", "Втори въпрос.");

        announcement.Replies.Select(reply => reply.Body)
            .ShouldBe(["Първи въпрос.", "Втори въпрос."]);
    }

    [Fact]
    public void A_reply_is_trimmed()
    {
        var reply = Published().Reply(Student, "  Георги Димитров  ", "  Ще дойда.  ");

        reply.AuthorName.ShouldBe("Георги Димитров");
        reply.Body.ShouldBe("Ще дойда.");
    }

    [Fact]
    public void An_empty_reply_is_rejected()
    {
        var announcement = Published();

        var reply = () => announcement.Reply(Student, "Георги Димитров", "   ");

        reply.ShouldThrow<DomainException>();
        announcement.Replies.ShouldBeEmpty();
    }

    [Fact]
    public void A_too_long_reply_is_rejected()
    {
        var announcement = Published();

        var reply = () => announcement.Reply(
            Student,
            "Георги Димитров",
            new string('а', AnnouncementReply.MaxBodyLength + 1));

        reply.ShouldThrow<DomainException>();
    }

    [Fact]
    public void A_reply_without_an_author_is_rejected()
    {
        var announcement = Published();

        var reply = () => announcement.Reply(Guid.Empty, "Георги Димитров", "Ще дойда.");

        reply.ShouldThrow<DomainException>();
    }

    [Fact]
    public void Several_students_may_reply_to_the_same_announcement()
    {
        var announcement = Published();
        var other = Guid.CreateVersion7();

        announcement.Reply(Student, "Георги Димитров", "Ще дойда.");
        announcement.Reply(other, "Явор Петров", "И аз.");

        announcement.Replies.Select(reply => reply.AuthorUserId).ShouldBe([Student, other]);
    }

    [Fact]
    public void Anyone_who_sees_the_announcement_may_reply()
    {
        var announcement = Published();
        var parent = Guid.CreateVersion7();

        announcement.Reply(Student, "Георги Димитров", "Може ли по-късно?");
        announcement.Reply(parent, "Петър Георгиев", "И аз питам същото.");
        announcement.Reply(Teacher, "Мария Петрова", "Да, обадете се в понеделник.");

        announcement.Replies.Select(reply => reply.AuthorName)
            .ShouldBe(["Георги Димитров", "Петър Георгиев", "Мария Петрова"]);
    }

    [Fact]
    public void The_author_may_join_the_conversation()
    {
        var announcement = Published();
        announcement.Reply(Student, "Георги Димитров", "Може ли по-късно?");

        var answer = announcement.Reply(Teacher, "Мария Петрова", "Да.");

        answer.AuthorUserId.ShouldBe(Teacher);
        announcement.Replies.Count.ShouldBe(2);
    }

    [Fact]
    public void An_edit_keeps_the_replies()
    {
        var announcement = Published();
        announcement.Reply(Student, "Георги Димитров", "Ще дойда.");

        announcement.Edit(Teacher, "Екскурзия", "Тръгваме в 8 часа.", announcement.PublishedAt);

        announcement.Replies.Count.ShouldBe(1);
    }
}
