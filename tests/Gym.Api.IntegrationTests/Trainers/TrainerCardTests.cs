using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.Configuration;
using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Files;
using Gym.Application.Trainers;
using Gym.Domain.Coaching;
using Gym.Domain.Members;
using Gym.Domain.Timetables;
using Gym.Domain.Trainers;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using SkiaSharp;

namespace Gym.Api.IntegrationTests.Trainers;

/// <summary>
/// A trainer's card (BUSINESS_RULES.md §15 <i>A trainer's card</i>, task 14.1): the Owner writes it and
/// gives the photo in the panel; a member reads it in the app, with the hours of the trainer's weekly
/// pattern and the count of their active students, which nobody types. The gym's public page shows the
/// same to anyone, for the trainers who have a photo.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class TrainerCardTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string PanelPath = "/api/trainers";
    private const string SitePath = "/api/site/coaching/trainers";
    private const string PublicPath = "/api/site/trainers";
    private const string TrainerPhone = "+989351234567";
    private const string MemberPhone = "+989121234567";

    // ---- The panel: the texts ----

    [Fact]
    public async Task CreateTrainer_WithACard_KeepsIt()
    {
        var (client, owner) = await OwnerAsync();

        using var response = await SendAsync(client, owner, HttpMethod.Post, PanelPath, new
        {
            fullName = "کیاوش رادور",
            phoneNumber = TrainerPhone,
            title = " مربی کلیستنیکس ",
            specialty = "بارفیکس و تعادل",
            experienceYears = 8,
            certificates = "",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var trainer = await TrainerAsync(response);
        trainer.Title.ShouldBe("مربی کلیستنیکس");
        trainer.Specialty.ShouldBe("بارفیکس و تعادل");
        trainer.ExperienceYears.ShouldBe(8);
        trainer.Certificates.ShouldBeNull();
        trainer.Photo.ShouldBeNull();
    }

    [Fact]
    public async Task UpdateTrainer_WithoutTheCard_ClearsIt()
    {
        var (client, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync(row => row.Describe(new TrainerProfile("مربی", "حجم", 12, "درجه ۲")));

        using var response = await SendAsync(client, owner, HttpMethod.Put, $"{PanelPath}/{trainer.Id}",
            new { fullName = trainer.FullName, phoneNumber = trainer.PhoneNumber, version = trainer.Version });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await TrainerAsync(response);
        updated.Title.ShouldBeNull();
        updated.ExperienceYears.ShouldBeNull();
    }

    [Fact]
    public async Task UpdateTrainer_YearsOutOfRange_Returns400WithItsCode()
    {
        var (client, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync();

        using var response = await SendAsync(client, owner, HttpMethod.Put, $"{PanelPath}/{trainer.Id}",
            new { fullName = trainer.FullName, phoneNumber = trainer.PhoneNumber, version = trainer.Version, experienceYears = 0 });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .ShouldContain(TrainerErrors.ExperienceYearsOutOfRange.Code);
    }

    // ---- The panel: the photo ----

    [Fact]
    public async Task SetPhoto_AsOwner_StoresItAndAnyoneWithItsAddressSeesIt()
    {
        var (client, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync();

        using var response = await UploadAsync(client, owner, trainer.Id, Photo(600, 800));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var photo = (await TrainerAsync(response)).Photo.ShouldNotBeNull();
        (photo.Width, photo.Height).ShouldBe((600, 800));

        // An <img> sends no token: the panel's address and the site's both answer without one.
        foreach (var path in new[] { $"{PanelPath}/photos/{photo.Id}/small", $"{SitePath}/photos/{photo.Id}/large" })
        {
            using var file = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
            file.StatusCode.ShouldBe(HttpStatusCode.OK);
            file.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("image/webp");
            file.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldContain("immutable");
        }
    }

    [Fact]
    public async Task SetPhoto_Again_ReplacesTheOldOneAndItsFiles()
    {
        var (client, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync();
        var first = await PhotoOfAsync(client, owner, trainer.Id);

        var second = await PhotoOfAsync(client, owner, trainer.Id);

        second.Id.ShouldNotBe(first.Id);
        File.Exists(FileOf(first.Id, TrainerPhoto.Large)).ShouldBeFalse();
        File.Exists(FileOf(first.Id, TrainerPhoto.Small)).ShouldBeFalse();
        File.Exists(FileOf(second.Id, TrainerPhoto.Large)).ShouldBeTrue();
        using var old = await client.GetAsync(
            new Uri($"{PanelPath}/photos/{first.Id}/large", UriKind.Relative), TestContext.Current.CancellationToken);
        old.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RemovePhoto_TakesItOffAndDeletesItsFiles()
    {
        var (client, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync();
        var photo = await PhotoOfAsync(client, owner, trainer.Id);

        using var response = await SendAsync(client, owner, HttpMethod.Delete, $"{PanelPath}/{trainer.Id}/photo");
        using var again = await SendAsync(client, owner, HttpMethod.Delete, $"{PanelPath}/{trainer.Id}/photo");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TrainerAsync(response)).Photo.ShouldBeNull();
        File.Exists(FileOf(photo.Id, TrainerPhoto.Large)).ShouldBeFalse();
        again.StatusCode.ShouldBe(HttpStatusCode.OK, "a trainer with no photo stays as they are.");
    }

    [Fact]
    public async Task SetPhoto_NotAPhoto_Returns400AndKeepsTheOldOne()
    {
        var (client, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync();
        var photo = await PhotoOfAsync(client, owner, trainer.Id);

        using var response = await UploadAsync(client, owner, trainer.Id, "not a photo"u8.ToArray());

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadErrorCodeAsync()).ShouldBe(PhotoErrors.Unreadable.Code);
        File.Exists(FileOf(photo.Id, TrainerPhoto.Large)).ShouldBeTrue();
    }

    [Fact]
    public async Task Photo_AsStaff_IsNotChanged()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "staff", role: Roles.Staff);
        var client = Fixture.CreateClient();
        var staff = await client.LoginForAccessTokenAsync("staff", TestUsers.Password);
        var trainer = await AddTrainerAsync();

        using var upload = await UploadAsync(client, staff, trainer.Id, Photo(60, 80));
        using var remove = await SendAsync(client, staff, HttpMethod.Delete, $"{PanelPath}/{trainer.Id}/photo");

        upload.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        remove.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Photo_OfAStoppedTrainer_IsInThePanelButNotOnTheSite()
    {
        var (client, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync();
        var photo = await PhotoOfAsync(client, owner, trainer.Id);
        using var stopped = await SendAsync(client, owner, HttpMethod.Post, $"{PanelPath}/{trainer.Id}/stop");
        stopped.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var panel = await client.GetAsync(
            new Uri($"{PanelPath}/photos/{photo.Id}/small", UriKind.Relative), TestContext.Current.CancellationToken);
        using var site = await client.GetAsync(
            new Uri($"{SitePath}/photos/{photo.Id}/small", UriKind.Relative), TestContext.Current.CancellationToken);

        panel.StatusCode.ShouldBe(HttpStatusCode.OK);
        site.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // ---- The app: the card ----

    [Fact]
    public async Task Card_AsAMember_ShowsTheTextsTheHoursAndTheActiveStudents()
    {
        var trainer = await AddTrainerAsync(row => row.Describe(new TrainerProfile("مربی کلیستنیکس", null, 8, null)));
        await AddPatternAsync(trainer.Id, startsIn: -3,
            Session(DayOfWeek.Tuesday, 16, 19), Session(DayOfWeek.Tuesday, 19, 22), Session(DayOfWeek.Saturday, 10, 12));
        // One whose coaching runs, one whose period is over: only the first is an active student.
        await AddStudentAsync(trainer.Id, "+989131110001", acceptedDaysAgo: 5);
        await AddStudentAsync(trainer.Id, "+989131110002", acceptedDaysAgo: 80);
        var (client, member) = await MemberAsync();

        using var response = await SendAsync(client, member, HttpMethod.Get, $"{SitePath}/{trainer.Id}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var card = await response.ReadJsonAsync();
        card.GetProperty("title").GetString().ShouldBe("مربی کلیستنیکس");
        card.GetProperty("specialty").ValueKind.ShouldBe(JsonValueKind.Null);
        card.GetProperty("experienceYears").GetInt32().ShouldBe(8);
        card.GetProperty("photo").ValueKind.ShouldBe(JsonValueKind.Null);
        card.GetProperty("activeStudents").GetInt32().ShouldBe(1);
        card.GetProperty("hours").EnumerateArray()
            .Select(day => $"{day.GetProperty("day").GetString()} {string.Join(',', day.GetProperty("stretches").EnumerateArray()
                .Select(stretch => $"{stretch.GetProperty("start").GetString()}-{stretch.GetProperty("end").GetString()}"))}")
            .ShouldBe(["Saturday 10:00:00-12:00:00", "Tuesday 16:00:00-22:00:00"]);
    }

    [Fact]
    public async Task Card_ANewPatternThatStartsLater_StillShowsTheOneInForce()
    {
        var trainer = await AddTrainerAsync();
        await AddPatternAsync(trainer.Id, startsIn: -10, Session(DayOfWeek.Monday, 10, 12));
        await AddPatternAsync(trainer.Id, startsIn: 5, Session(DayOfWeek.Friday, 8, 9));
        var (client, member) = await MemberAsync();

        using var response = await SendAsync(client, member, HttpMethod.Get, $"{SitePath}/{trainer.Id}");

        (await response.ReadJsonAsync()).GetProperty("hours").EnumerateArray()
            .ShouldHaveSingleItem().GetProperty("day").GetString().ShouldBe("Monday");
    }

    [Fact]
    public async Task Card_AFirstPatternThatHasNotStarted_ShowsIt()
    {
        var trainer = await AddTrainerAsync();
        await AddPatternAsync(trainer.Id, startsIn: 2, Session(DayOfWeek.Friday, 8, 9));
        var (client, member) = await MemberAsync();

        using var response = await SendAsync(client, member, HttpMethod.Get, $"{SitePath}/{trainer.Id}");

        (await response.ReadJsonAsync()).GetProperty("hours").EnumerateArray()
            .ShouldHaveSingleItem().GetProperty("day").GetString().ShouldBe("Friday");
    }

    [Fact]
    public async Task Card_OfAStoppedTrainer_Returns404()
    {
        var trainer = await AddTrainerAsync(row => row.Stop(new DateOnly(2026, 10, 20)));
        var (client, member) = await MemberAsync();

        using var response = await SendAsync(client, member, HttpMethod.Get, $"{SitePath}/{trainer.Id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadErrorCodeAsync()).ShouldBe(TrainerErrors.NotFound.Code);
    }

    [Fact]
    public async Task Card_AStudentWithNoCoachingPeriod_CountsAsActive()
    {
        // A link from before 15.7h whose trainer has not typed the days left yet has no period at all.
        // Accepted long ago, so a period of its own would be over by now and the student not counted.
        var trainer = await AddTrainerAsync();
        await AddStudentAsync(trainer.Id, "+989131110001", acceptedDaysAgo: 80);
        await RemovePeriodsAsync();
        var (client, member) = await MemberAsync();

        using var response = await SendAsync(client, member, HttpMethod.Get, $"{SitePath}/{trainer.Id}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadJsonAsync()).GetProperty("activeStudents").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Card_AsAMemberWhoIsATrainerNow_Returns422()
    {
        // Task 15.7r: a trainer picks no trainer, so they read no card, another trainer's or their own.
        var other = await AddTrainerAsync();
        var self = await AddTrainerAsync(phone: MemberPhone);
        var (client, member) = await MemberAsync();

        using var others = await SendAsync(client, member, HttpMethod.Get, $"{SitePath}/{other.Id}");
        using var own = await SendAsync(client, member, HttpMethod.Get, $"{SitePath}/{self.Id}");

        others.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await others.ReadErrorCodeAsync()).ShouldBe(CoachingErrors.TrainerCannotPick.Code);
        own.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Card_WithoutSigningIn_Returns401()
    {
        var trainer = await AddTrainerAsync();

        using var response = await Fixture.CreateClient().GetAsync(
            new Uri($"{SitePath}/{trainer.Id}", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ListAndMyTrainer_CarryTheTitleAndThePhoto()
    {
        var (panel, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync(row => row.Describe(new TrainerProfile("مربی کلیستنیکس", null, 5, null)));
        var photo = await PhotoOfAsync(panel, owner, trainer.Id);
        await AddStudentAsync(trainer.Id, MemberPhone, acceptedDaysAgo: 1);
        var (client, member) = await SignedInAsync(MemberPhone);

        using var list = await SendAsync(client, member, HttpMethod.Get, SitePath);
        using var mine = await SendAsync(client, member, HttpMethod.Get, "/api/site/coaching/my-trainer");
        var choice = (await list.ReadJsonAsync()).EnumerateArray().ShouldHaveSingleItem();

        foreach (var row in new[]
        {
            choice,
            (await mine.ReadJsonAsync()).GetProperty("trainer"),
        })
        {
            row.GetProperty("title").GetString().ShouldBe("مربی کلیستنیکس");
            row.GetProperty("photoId").GetGuid().ShouldBe(photo.Id);
        }

        // The years stand under each name on the home of a member with no trainer.
        choice.GetProperty("experienceYears").GetInt32().ShouldBe(5);
    }

    // ---- The panel: how many students each trainer has ----

    [Fact]
    public async Task ListTrainers_AsOwner_CountsEachTrainersActiveStudents()
    {
        var (client, owner) = await OwnerAsync();
        var busy = await AddTrainerAsync();
        var free = await AddTrainerAsync(phone: "+989351234568");
        await AddStudentAsync(busy.Id, "+989131110001", acceptedDaysAgo: 5);
        await AddStudentAsync(busy.Id, "+989131110002", acceptedDaysAgo: 1);
        await AddStudentAsync(busy.Id, "+989131110003", acceptedDaysAgo: 80);

        using var response = await SendAsync(client, owner, HttpMethod.Get, PanelPath);

        var trainers = (await response.Content.ReadFromJsonAsync<List<TrainerResponse>>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
        trainers.Single(row => row.Id == busy.Id).ActiveStudents.ShouldBe(2, "the one whose period is over is not active.");
        trainers.Single(row => row.Id == free.Id).ActiveStudents.ShouldBe(0);
    }

    [Fact]
    public async Task StopTrainer_WithStudents_AnswersWithNone()
    {
        var (client, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync();
        await AddStudentAsync(trainer.Id, "+989131110001", acceptedDaysAgo: 5);

        using var edited = await SendAsync(client, owner, HttpMethod.Put, $"{PanelPath}/{trainer.Id}",
            new { fullName = trainer.FullName, phoneNumber = trainer.PhoneNumber, version = trainer.Version });
        using var stopped = await SendAsync(client, owner, HttpMethod.Post, $"{PanelPath}/{trainer.Id}/stop");

        (await TrainerAsync(edited)).ActiveStudents.ShouldBe(1);
        (await TrainerAsync(stopped)).ActiveStudents.ShouldBe(0, "their students' links end with them.");
    }

    // ---- The gym's public page ----

    [Fact]
    public async Task PublicTrainers_WithoutSigningIn_ShowWhatTheCardSaysAndNothingElse()
    {
        var (panel, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync(row => row.Describe(new TrainerProfile("مربی کلیستنیکس", "بارفیکس", 5, null)));
        var photo = await PhotoOfAsync(panel, owner, trainer.Id);
        await AddPatternAsync(trainer.Id, startsIn: -3, Session(DayOfWeek.Tuesday, 16, 19), Session(DayOfWeek.Tuesday, 19, 22));
        await AddStudentAsync(trainer.Id, "+989131110001", acceptedDaysAgo: 5);

        var card = (await PublicTrainersAsync()).ShouldHaveSingleItem();

        // The whole answer, by name: the phone and the rest of the panel's never reach a stranger.
        card.EnumerateObject().Select(property => property.Name).ShouldBe(
        [
            "trainerId", "fullName", "title", "specialty", "experienceYears", "certificates", "photo", "hours", "activeStudents",
        ]);
        card.GetProperty("trainerId").GetGuid().ShouldBe(trainer.Id);
        card.GetProperty("fullName").GetString().ShouldBe("کیاوش رادور");
        card.GetProperty("title").GetString().ShouldBe("مربی کلیستنیکس");
        card.GetProperty("specialty").GetString().ShouldBe("بارفیکس");
        card.GetProperty("experienceYears").GetInt32().ShouldBe(5);
        card.GetProperty("certificates").ValueKind.ShouldBe(JsonValueKind.Null);
        card.GetProperty("photo").GetProperty("id").GetGuid().ShouldBe(photo.Id);
        card.GetProperty("activeStudents").GetInt32().ShouldBe(1);
        var day = card.GetProperty("hours").EnumerateArray().ShouldHaveSingleItem();
        day.GetProperty("day").GetString().ShouldBe("Tuesday");
        var stretch = day.GetProperty("stretches").EnumerateArray().ShouldHaveSingleItem();
        stretch.GetProperty("start").GetString().ShouldBe("16:00:00");
        stretch.GetProperty("end").GetString().ShouldBe("22:00:00");
    }

    [Fact]
    public async Task PublicTrainers_WithoutAPhotoOrStopped_AreNotShown()
    {
        var (panel, owner) = await OwnerAsync();
        var shown = await AddTrainerAsync();
        await PhotoOfAsync(panel, owner, shown.Id);
        await AddTrainerAsync(phone: "+989351234568");
        var stopped = await AddTrainerAsync(phone: "+989351234569");
        await PhotoOfAsync(panel, owner, stopped.Id);
        using var stop = await SendAsync(panel, owner, HttpMethod.Post, $"{PanelPath}/{stopped.Id}/stop");
        stop.StatusCode.ShouldBe(HttpStatusCode.OK);

        (await PublicTrainersAsync()).ShouldHaveSingleItem().GetProperty("trainerId").GetGuid().ShouldBe(shown.Id);
    }

    [Fact]
    public async Task PublicTrainers_Several_AreByNameEachWithTheirOwnStudents()
    {
        // Added last to first, so neither the order they were added in nor their ids give the answer.
        var (panel, owner) = await OwnerAsync();
        foreach (var (name, phone, students) in new[]
        {
            ("پویا", "+989351234561", 0), ("بهرام", "+989351234562", 2), ("آرش", "+989351234563", 1),
        })
        {
            var trainer = await AddTrainerAsync(row => row.Update(name, phone).IsSuccess.ShouldBeTrue());
            await PhotoOfAsync(panel, owner, trainer.Id);
            for (var i = 0; i < students; i++)
            {
                await AddStudentAsync(trainer.Id, $"+98913{phone[^1]}11000{i}", acceptedDaysAgo: 5);
            }
        }

        (await PublicTrainersAsync())
            .Select(card => (card.GetProperty("fullName").GetString(), card.GetProperty("activeStudents").GetInt32()))
            .ShouldBe([("آرش", 1), ("بهرام", 2), ("پویا", 0)]);
    }

    [Fact]
    public async Task PublicTrainers_AfterAChangeInThePanel_AreTheNewOnes()
    {
        var (panel, owner) = await OwnerAsync();
        var trainer = await AddTrainerAsync();
        await PhotoOfAsync(panel, owner, trainer.Id);
        (await PublicTrainersAsync()).ShouldHaveSingleItem();

        using var removed = await SendAsync(panel, owner, HttpMethod.Delete, $"{PanelPath}/{trainer.Id}/photo");

        removed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PublicTrainersAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task PublicTrainers_MoreThanTheLimitFromOneAddress_IsTurnedAway()
    {
        using var client = Fixture.CreateClient(new Dictionary<string, string?>
        {
            [$"{SiteTrainersRateLimitOptions.SectionName}:PermitLimit"] = "1",
        });
        await PublicTrainersAsync(client);

        using var second = await client.GetAsync(new Uri(PublicPath, UriKind.Relative), TestContext.Current.CancellationToken);

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    // ---- The database holds the rules too ----

    [Theory]
    [InlineData("UPDATE trainers SET title = '  '", "ck_trainers_title_not_blank")]
    [InlineData("UPDATE trainers SET experience_years = 0", "ck_trainers_experience_years")]
    [InlineData("UPDATE trainers SET photo_id = gen_random_uuid()", "ck_trainers_photo_with_size")]
    public async Task Database_ABrokenCard_IsRefused(string sql, string constraint)
    {
        await AddTrainerAsync();
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var refused = await Should.ThrowAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken));

        refused.ConstraintName.ShouldBe(constraint);
    }

    // ---- Helpers ----

    /// <summary>What a visitor of the public page, signed in to nothing, reads.</summary>
    private async Task<List<JsonElement>> PublicTrainersAsync(HttpClient? client = null)
    {
        using var response = await (client ?? Fixture.CreateClient())
            .GetAsync(new Uri(PublicPath, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return [.. (await response.ReadJsonAsync()).EnumerateArray()];
    }

    private async Task<(HttpClient Client, string Token)> OwnerAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password));
    }

    private async Task<(HttpClient Client, string Token)> MemberAsync()
    {
        await AddMemberAsync(MemberPhone);

        return await SignedInAsync(MemberPhone);
    }

    private async Task<(HttpClient Client, string Token)> SignedInAsync(string phone)
    {
        var client = Fixture.CreateClient();
        using var signIn = await client.SignInWithCodeAsync(Fixture, phone);
        signIn.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (client, (await signIn.ReadJsonAsync()).GetProperty("access").GetProperty("accessToken").GetString()!);
    }

    private async Task<Member> AddMemberAsync(string phone)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = TestMembers.Seed("سارا احمدی", phone);
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    private async Task<Trainer> AddTrainerAsync(Action<Trainer>? change = null, string phone = TrainerPhone)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var trainer = Trainer.Create("کیاوش رادور", phone, new DateOnly(2026, 10, 1)).Value;
        change?.Invoke(trainer);
        db.Trainers.Add(trainer);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return trainer;
    }

    private async Task AddPatternAsync(Guid trainerId, int startsIn, params WeeklySession[] sessions)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var startsOn = scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today().AddDays(startsIn);
        // Made the day before it starts, as the trainer would have.
        db.WeekPatterns.Add(WeekPattern.Create(trainerId, startsOn, sessions, startsOn.AddDays(-1)).Value);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A member the trainer accepted some days ago, with the usual 30-day period.</summary>
    private async Task AddStudentAsync(Guid trainerId, string phone, int acceptedDaysAgo)
    {
        var member = await AddMemberAsync(phone);
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var day = scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today().AddDays(-acceptedDaysAgo);
        var request = TrainerRequest.Create(member.Id, trainerId, day, 0).Value;
        db.TrainerRequests.Add(request);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.TrainerLinks.Add(request.Accept(day).Value);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Leaves every link without a period, as the links made before 15.7h were.</summary>
    private async Task RemovePeriodsAsync()
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .ExecuteSqlAsync($"DELETE FROM coaching_periods", TestContext.Current.CancellationToken);
    }

    private static WeeklySession Session(DayOfWeek day, int from, int to) => new(day, new TimeOnly(from, 0), new TimeOnly(to, 0), Capacity: 5);

    private string FileOf(Guid photoId, string size) => Path.Combine(Fixture.FilesRoot, TrainerPhoto.KeyOf(photoId, size));

    private static async Task<TrainerPhotoResponse> PhotoOfAsync(HttpClient client, string token, Guid trainerId)
    {
        using var response = await UploadAsync(client, token, trainerId, Photo(60, 80));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await TrainerAsync(response)).Photo.ShouldNotBeNull();
    }

    private static byte[] Photo(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.SaddleBrown);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    private static async Task<TrainerResponse> TrainerAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<TrainerResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, string token, Guid trainerId, byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var form = new MultipartFormDataContent { { file, "file", "photo.jpg" } };
        var request = new HttpRequestMessage(HttpMethod.Post, $"{PanelPath}/{trainerId}/photo") { Content = form };

        return client.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string token, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);
    }
}
