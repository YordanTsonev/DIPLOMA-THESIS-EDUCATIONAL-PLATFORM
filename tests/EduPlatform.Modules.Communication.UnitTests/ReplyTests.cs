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
    public void A_student_reply_opens_its_own_thread()
    {
        var reply = Published().Reply(Student, "Георги Димитров", "Имам въпрос.");

        reply.StudentUserId.ShouldBe(Student);
        reply.AuthorUserId.ShouldBe(Student);
    }

    [Fact]
    public void The_author_may_answer_in_a_students_thread()
    {
        var announcement = Published();
        announcement.Reply(Student, "Георги Димитров", "Имам въпрос.");

        var answer = announcement.Answer(Teacher, "Мария Петрова", Student, "Ето отговора.");

        answer.StudentUserId.ShouldBe(Student);
        answer.AuthorUserId.ShouldBe(Teacher);
        answer.AuthorName.ShouldBe("Мария Петрова");
        announcement.Replies.Count.ShouldBe(2);
    }

    [Fact]
    public void Someone_else_may_not_answer()
    {
        var announcement = Published();
        announcement.Reply(Student, "Георги Димитров", "Имам въпрос.");

        var answer = () => announcement.Answer(Guid.CreateVersion7(), "Чужд", Student, "Отговор.");

        answer.ShouldThrow<ForbiddenException>();
    }

    [Fact]
    public void The_author_may_not_answer_a_student_who_never_wrote()
    {
        var announcement = Published();
        announcement.Reply(Student, "Георги Димитров", "Имам въпрос.");

        var answer = () => announcement.Answer(Teacher, "Мария Петрова", Guid.CreateVersion7(), "Отговор.");

        answer.ShouldThrow<DomainException>();
    }

    [Fact]
    public void Each_student_keeps_a_separate_thread()
    {
        var announcement = Published();
        var other = Guid.CreateVersion7();
        announcement.Reply(Student, "Георги Димитров", "Първи въпрос.");
        announcement.Reply(other, "Явор Петров", "Втори въпрос.");

        announcement.Answer(Teacher, "Мария Петрова", other, "Отговор за Явор.");

        announcement.Replies.Count(reply => reply.StudentUserId == Student).ShouldBe(1);
        announcement.Replies.Count(reply => reply.StudentUserId == other).ShouldBe(2);
    }

    [Fact]
    public void An_empty_answer_is_rejected()
    {
        var announcement = Published();
        announcement.Reply(Student, "Георги Димитров", "Имам въпрос.");

        var answer = () => announcement.Answer(Teacher, "Мария Петрова", Student, "   ");

        answer.ShouldThrow<DomainException>();
        announcement.Replies.Count.ShouldBe(1);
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
