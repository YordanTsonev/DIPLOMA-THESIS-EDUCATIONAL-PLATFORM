using EduPlatform.BuildingBlocks.Domain;
using EduPlatform.Modules.Identity.Domain;
using Shouldly;

namespace EduPlatform.Modules.Identity.UnitTests;

public sealed class AccessKeyTests
{
    private static readonly Guid Owner = Guid.CreateVersion7();

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Later = Now.AddDays(365);

    [Fact]
    public void A_fresh_key_is_usable()
    {
        var key = AccessKey.Issue(Owner, "Claude Desktop", "hash", Later);

        key.IsUsable(Now).ShouldBeTrue();
        key.IsRevoked.ShouldBeFalse();
        key.LastUsedAt.ShouldBeNull();
    }

    [Fact]
    public void A_key_without_an_owner_is_refused()
    {
        Should.Throw<DomainException>(() => AccessKey.Issue(Guid.Empty, "name", "hash", Later));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_key_without_a_name_is_refused(string? name)
    {
        Should.Throw<DomainException>(() => AccessKey.Issue(Owner, name, "hash", Later));
    }

    [Fact]
    public void A_key_name_longer_than_the_limit_is_refused()
    {
        var name = new string('x', AccessKey.MaxNameLength + 1);

        Should.Throw<DomainException>(() => AccessKey.Issue(Owner, name, "hash", Later));
    }

    [Fact]
    public void A_key_without_a_hash_is_refused()
    {
        Should.Throw<DomainException>(() => AccessKey.Issue(Owner, "name", "  ", Later));
    }

    [Fact]
    public void The_name_is_trimmed()
    {
        var key = AccessKey.Issue(Owner, "  Claude Desktop  ", "hash", Later);

        key.Name.ShouldBe("Claude Desktop");
    }

    [Fact]
    public void An_expired_key_is_no_longer_usable()
    {
        var key = AccessKey.Issue(Owner, "name", "hash", Now.AddHours(1));

        key.IsUsable(Now.AddHours(2)).ShouldBeFalse();
        key.HasExpired(Now.AddHours(2)).ShouldBeTrue();
    }

    [Fact]
    public void A_revoked_key_is_no_longer_usable()
    {
        var key = AccessKey.Issue(Owner, "name", "hash", Later);

        key.Revoke();

        key.IsUsable(Now).ShouldBeFalse();
        key.IsRevoked.ShouldBeTrue();
    }

    [Fact]
    public void Revoking_twice_keeps_the_first_moment()
    {
        var key = AccessKey.Issue(Owner, "name", "hash", Later);
        key.Revoke();
        var first = key.RevokedAt;

        key.Revoke();

        key.RevokedAt.ShouldBe(first);
    }

    [Fact]
    public void Using_a_key_records_the_moment()
    {
        var key = AccessKey.Issue(Owner, "name", "hash", Later);

        key.MarkUsed(Now);

        key.LastUsedAt.ShouldBe(Now);
    }
}
