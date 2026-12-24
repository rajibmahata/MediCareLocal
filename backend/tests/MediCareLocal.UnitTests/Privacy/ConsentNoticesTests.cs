using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.UnitTests.Privacy;

public sealed class ConsentNoticesTests
{
    public static TheoryData<string> Versions => [.. ConsentNotices.Versions];

    [Theory]
    [MemberData(nameof(Versions))]
    public void EveryPurpose_HasACompleteNoticeInEveryLanguageOfTheApp(string version)
    {
        var notices = ConsentNotices.Read(version);

        string[] purposes = [.. ConsentPurposes.Of(ConsentSubject.Patient), .. ConsentPurposes.Of(ConsentSubject.Staff)];
        var expected = purposes.SelectMany(purpose => new[] { Locale.En, Locale.Hi, Locale.Bn }.Select(locale => (purpose, locale)));
        Assert.Equal(expected.Order(), notices.Select(notice => (notice.Purpose, notice.Locale)).Order());
        Assert.All(notices, notice => Assert.All(
            new[] { notice.Title, notice.Data, notice.Use, notice.Withdraw, notice.Complain },
            text => Assert.False(string.IsNullOrWhiteSpace(text))));
    }

    [Fact]
    public void NoticesOfOneLanguage_AreInThatLanguage()
    {
        Assert.All(ConsentNotices.Current, notice => Assert.Contains(notice.Withdraw, letter => notice.Locale switch
        {
            Locale.Hi => letter is >= '\u0900' and <= '\u097F',
            Locale.Bn => letter is >= '\u0980' and <= '\u09FF',
            _ => char.IsAsciiLetter(letter),
        }));
    }

    [Fact]
    public void Versions_AreDates_SoTheLatestOneIsCurrent()
    {
        Assert.All(ConsentNotices.Versions, version =>
            Assert.True(DateOnly.TryParseExact(version, "yyyy-MM-dd", out _), version));
        Assert.Equal(ConsentNotices.Versions.Max(StringComparer.Ordinal), ConsentNotices.CurrentVersion);
    }
}
