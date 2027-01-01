using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Communication.Domain;
using Shouldly;

namespace EduPlatform.Modules.Communication.UnitTests;

public sealed class AnnouncementTests
{
    private static readonly Guid Author = Guid.CreateVersion7();
    private static readonly Guid SchoolClass = Guid.CreateVersion7();

    [Fact]
    public void An_announcement_for_a_class_keeps_the_class()
    {
        var announcement = Announcement.ForClass(Author, "Мария Петрова", SchoolClass, "9А", "Родителска среща", "В сряда от 18 часа.");

        announcement.Audience.ShouldBe(AnnouncementAudience.SchoolClass);
        announcement.SchoolClassId.ShouldBe(SchoolClass);
        announcement.SchoolClassName.ShouldBe("9А");
    }

    [Fact]
    public void An_announcement_for_the_school_has_no_class()
    {
        var announcement = Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "Училището не работи.");

        announcement.Audience.ShouldBe(AnnouncementAudience.School);
        announcement.SchoolClassId.ShouldBeNull();
        announcement.SchoolClassName.ShouldBeNull();
    }

    [Fact]
    public void The_text_is_trimmed()
    {
        var announcement = Announcement.ForSchool(Author, "  Мария Петрова  ", "  Ваканция  ", "  Почивка.  ");

        announcement.AuthorName.ShouldBe("Мария Петрова");
        announcement.Title.ShouldBe("Ваканция");
        announcement.Body.ShouldBe("Почивка.");
    }

    [Fact]
    public void An_empty_title_is_rejected()
    {
        var publish = () => Announcement.ForSchool(Author, "Мария Петрова", "   ", "Почивка.");

        publish.ShouldThrow<DomainException>();
    }

    [Fact]
    public void An_empty_message_is_rejected()
    {
        var publish = () => Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "");

        publish.ShouldThrow<DomainException>();
    }

    [Fact]
    public void A_too_long_title_is_rejected()
    {
        var publish = () => Announcement.ForSchool(
            Author,
            "Мария Петрова",
            new string('а', Announcement.MaxTitleLength + 1),
            "Почивка.");

        publish.ShouldThrow<DomainException>();
    }

    [Fact]
    public void An_announcement_without_an_author_is_rejected()
    {
        var publish = () => Announcement.ForSchool(Guid.Empty, "Мария Петрова", "Ваканция", "Почивка.");

        publish.ShouldThrow<DomainException>();
    }

    [Fact]
    public void An_announcement_without_a_class_is_rejected()
    {
        var publish = () => Announcement.ForClass(Author, "Мария Петрова", Guid.Empty, "9А", "Среща", "В сряда.");

        publish.ShouldThrow<DomainException>();
    }

    [Fact]
    public void The_delivery_is_recorded()
    {
        var announcement = Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "Почивка.");

        announcement.RecipientCount.ShouldBe(0);

        announcement.RecordDelivery(42);

        announcement.RecipientCount.ShouldBe(42);
    }

    [Fact]
    public void The_author_may_edit_within_the_window()
    {
        var announcement = Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "Почивка.");
        var soon = announcement.PublishedAt.AddMinutes(Announcement.EditWindowMinutes - 1);

        announcement.Edit(Author, "Зимна ваканция", "Почивка до 4 януари.", soon);

        announcement.Title.ShouldBe("Зимна ваканция");
        announcement.Body.ShouldBe("Почивка до 4 януари.");
        announcement.EditedAt.ShouldBe(soon);
    }

    [Fact]
    public void An_announcement_starts_unedited()
    {
        var announcement = Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "Почивка.");

        announcement.EditedAt.ShouldBeNull();
    }

    [Fact]
    public void An_edit_after_the_window_is_rejected()
    {
        var announcement = Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "Почивка.");
        var late = announcement.PublishedAt.AddMinutes(Announcement.EditWindowMinutes).AddSeconds(1);

        var edit = () => announcement.Edit(Author, "Късно", "Късно.", late);

        edit.ShouldThrow<DomainException>();
    }

    [Fact]
    public void An_edit_on_the_last_moment_is_allowed()
    {
        var announcement = Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "Почивка.");
        var edge = announcement.PublishedAt.AddMinutes(Announcement.EditWindowMinutes);

        announcement.Edit(Author, "Точно навреме", "Почивка.", edge);

        announcement.Title.ShouldBe("Точно навреме");
    }

    [Fact]
    public void Someone_else_may_not_edit()
    {
        var announcement = Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "Почивка.");

        var edit = () => announcement.Edit(
            Guid.CreateVersion7(),
            "Чуждо",
            "Чуждо.",
            announcement.PublishedAt);

        edit.ShouldThrow<ForbiddenException>();
    }

    [Fact]
    public void An_edit_keeps_the_audience()
    {
        var announcement = Announcement.ForClass(Author, "Мария Петрова", SchoolClass, "9А", "Среща", "В сряда.");

        announcement.Edit(Author, "Среща", "В четвъртък.", announcement.PublishedAt);

        announcement.Audience.ShouldBe(AnnouncementAudience.SchoolClass);
        announcement.SchoolClassId.ShouldBe(SchoolClass);
    }

    [Fact]
    public void An_edit_to_an_empty_title_is_rejected()
    {
        var announcement = Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "Почивка.");

        var edit = () => announcement.Edit(Author, "  ", "Почивка.", announcement.PublishedAt);

        edit.ShouldThrow<DomainException>();
    }

    [Fact]
    public void A_negative_delivery_is_rejected()
    {
        var announcement = Announcement.ForSchool(Author, "Мария Петрова", "Ваканция", "Почивка.");

        var record = () => announcement.RecordDelivery(-1);

        record.ShouldThrow<DomainException>();
    }
}
