using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Domain.Audit;
using Gym.Domain.Coaching;
using Gym.Domain.Members;
using Gym.Domain.Trainers;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.Coaching;

/// <summary>
/// «شاگردان قبلی» (BUSINESS_RULES.md §15 <i>Past students</i>, task 15.7s): the trainer moves an
/// inactive student there and back; the link stays open, a «تمدید» brings them straight back to
/// «شاگردان من», and the member sees nothing of it.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class PastStudentsTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string MemberPhone = "+989121234567";
    private const string TrainerPhone = "+989351234567";
    private const string OtherTrainerPhone = "+989361234567";
    private const string StudentsPath = "/api/site/coaching/students";
    private const string MyTrainerPath = "/api/site/coaching/my-trainer";

    // ---- «به قبلی‌ها» ----

    [Fact]
    public async Task MoveToPast_PeriodOver_MarkedTodayAndStillTheTrainersStudent()
    {
        var gym = await InactiveGymAsync();

        using var moved = await MoveAsync(gym);

        moved.StatusCode.ShouldBe(HttpStatusCode.OK);
        var student = (await moved.ReadJsonAsync()).GetProperty("students").EnumerateArray().ShouldHaveSingleItem();
        student.GetProperty("movedToPastOn").GetString().ShouldBe(Iso(Today()));
        (await LinkAsync()).IsOpen.ShouldBeTrue();
    }

    [Fact]
    public async Task MoveToPast_MemberSeesTheirTrainerAsBefore()
    {
        // Only the trainer's sorting: «مربی من» does not change.
        var gym = await InactiveGymAsync();
        var before = await GetJsonAsync(gym.Client, MyTrainerPath, gym.MemberToken);

        using (var moved = await MoveAsync(gym))
        {
            moved.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var after = await GetJsonAsync(gym.Client, MyTrainerPath, gym.MemberToken);
        after.GetRawText().ShouldBe(before.GetRawText());
    }

    [Fact]
    public async Task MoveToPast_PeriodRunning_Returns422()
    {
        var gym = await LinkedGymAsync(days: 30);

        using var moved = await MoveAsync(gym);

        moved.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await moved.ReadErrorCodeAsync()).ShouldBe(CoachingErrors.StudentNotInactive.Code);
        (await LinkAsync()).MovedToPastOn.ShouldBeNull();
    }

    [Fact]
    public async Task MoveToPast_NotTheTrainersStudent_Returns404()
    {
        var gym = await GymAsync();

        using var moved = await MoveAsync(gym);

        moved.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await moved.ReadErrorCodeAsync()).ShouldBe(CoachingErrors.StudentNotFound.Code);
    }

    [Fact]
    public async Task MoveToPast_AnotherTrainersStudent_Returns404()
    {
        var gym = await InactiveGymAsync();
        await AddTrainerAsync("مهدی رحیمی", OtherTrainerPhone);
        var otherToken = await SignInAsync(gym.Client, OtherTrainerPhone);

        using var moved = await MoveAsync(gym, otherToken);

        moved.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await LinkAsync()).MovedToPastOn.ShouldBeNull();
    }

    [Fact]
    public async Task MoveToPast_AsMember_Returns403()
    {
        var gym = await InactiveGymAsync();

        using var moved = await MoveAsync(gym, gym.MemberToken);

        moved.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task MoveToPast_WrittenToTheAuditLog()
    {
        var gym = await InactiveGymAsync();

        using var moved = await MoveAsync(gym);

        moved.StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var scope = Fixture.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs.AsNoTracking()
            .Where(row => row.EntityType == nameof(TrainerLink) && row.Action == AuditAction.Update)
            .ToListAsync(TestContext.Current.CancellationToken);
        rows.ShouldContain(row => row.NewValues != null && row.NewValues.Contains(nameof(TrainerLink.MovedToPastOn)));
    }

    // ---- «بازگرداندن» ----

    [Fact]
    public async Task BringBack_Past_BackAmongTheInactive()
    {
        var gym = await PastGymAsync();

        using var back = await BringBackAsync(gym);

        back.StatusCode.ShouldBe(HttpStatusCode.OK);
        var student = (await back.ReadJsonAsync()).GetProperty("students").EnumerateArray().ShouldHaveSingleItem();
        student.GetProperty("movedToPastOn").ValueKind.ShouldBe(JsonValueKind.Null);
        (await LinkAsync()).IsOpen.ShouldBeTrue();
    }

    [Fact]
    public async Task BringBack_NotTheTrainersStudent_Returns404()
    {
        var gym = await GymAsync();

        using var back = await BringBackAsync(gym);

        back.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task BringBack_AnotherTrainersStudent_Returns404AndTheMarkStays()
    {
        var gym = await PastGymAsync();
        await AddTrainerAsync("مهدی رحیمی", OtherTrainerPhone);
        var otherToken = await SignInAsync(gym.Client, OtherTrainerPhone);

        using var back = await BringBackAsync(gym, otherToken);

        back.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await LinkAsync()).MovedToPastOn.ShouldNotBeNull();
    }

    [Fact]
    public async Task BringBack_AsMember_Returns403()
    {
        var gym = await PastGymAsync();

        using var back = await BringBackAsync(gym, gym.MemberToken);

        back.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await LinkAsync()).MovedToPastOn.ShouldNotBeNull();
    }

    // ---- A «تمدید» brings them straight back ----

    [Fact]
    public async Task Renew_Past_BackAmongTheActive()
    {
        var gym = await PastGymAsync();

        using var renewed = await SendJsonAsync(gym, $"{StudentsPath}/{gym.MemberId}/period", new { days = 30 });

        renewed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await LinkAsync()).MovedToPastOn.ShouldBeNull();
        var student = (await GetJsonAsync(gym.Client, StudentsPath, gym.TrainerToken))
            .GetProperty("students").EnumerateArray().ShouldHaveSingleItem();
        student.GetProperty("movedToPastOn").ValueKind.ShouldBe(JsonValueKind.Null);
        // Active again: the new period runs from today.
        DateOnly.Parse(student.GetProperty("periodEndsOn").GetString()!, CultureInfo.InvariantCulture)
            .ShouldBeGreaterThanOrEqualTo(Today());
    }

    [Fact]
    public async Task RenewalRequest_Past_ReachesTheTrainerAndItsAcceptanceBringsThemBack()
    {
        var gym = await PastGymAsync();
        using (var asked = await gym.Client.SendAsync(
            Send(HttpMethod.Post, $"{MyTrainerPath}/renewal-request", gym.MemberToken), TestContext.Current.CancellationToken))
        {
            asked.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var students = await GetJsonAsync(gym.Client, StudentsPath, gym.TrainerToken);
        var renewalId = students.GetProperty("renewalRequests").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("requestId").GetGuid();
        using var accepted = await SendJsonAsync(gym, $"/api/site/coaching/renewal-requests/{renewalId}/accept", new { days = 30 });

        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await accepted.ReadJsonAsync()).GetProperty("students").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("movedToPastOn").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task EndStudent_Past_Ends()
    {
        // «پایان مربی‌گری» still ends the coaching of a student in «شاگردان قبلی».
        var gym = await PastGymAsync();

        using var ended = await gym.Client.SendAsync(
            Send(HttpMethod.Post, $"{StudentsPath}/{gym.MemberId}/end", gym.TrainerToken), TestContext.Current.CancellationToken);

        ended.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ended.ReadJsonAsync()).GetProperty("students").GetArrayLength().ShouldBe(0);
        (await LinkAsync()).IsOpen.ShouldBeFalse();
    }

    // ---- The database ----

    [Fact]
    public async Task Update_MovedBeforeTheLinkBegan_RefusedByTheDatabase()
    {
        await LinkedGymAsync(days: 30);
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var exception = await Should.ThrowAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            "UPDATE trainer_links SET moved_to_past_on = started_on - 1", TestContext.Current.CancellationToken));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe("ck_trainer_links_moved_to_past_on_not_before_started_on");
    }

    // ---- Helpers ----

    /// <summary>A trainer and a member, both signed in, not linked.</summary>
    private async Task<Gym> GymAsync()
    {
        var member = await AddMemberAsync();
        await AddTrainerAsync("رضا محمدی", TrainerPhone);
        var client = Fixture.CreateClient();

        return new Gym(client, await SignInAsync(client, TrainerPhone), await SignInAsync(client, MemberPhone), member.Id);
    }

    /// <summary>The member is the trainer's student from today, for <paramref name="days"/> days.</summary>
    private async Task<Gym> LinkedGymAsync(int days)
    {
        var gym = await GymAsync();
        var requestId = await RequestIdAsync(gym);
        using var accepted = await SendJsonAsync(gym, $"/api/site/coaching/requests/{requestId}/accept", new { days });
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);

        return gym;
    }

    /// <summary>A student whose 30-day period ended eleven days ago (from 40 days back to 11): an inactive one.</summary>
    private async Task<Gym> InactiveGymAsync()
    {
        var gym = await LinkedGymAsync(days: 30);
        await MovePeriodBackAsync(40);

        return gym;
    }

    /// <summary>An inactive student the trainer has moved to «شاگردان قبلی».</summary>
    private async Task<Gym> PastGymAsync()
    {
        var gym = await InactiveGymAsync();
        using var moved = await MoveAsync(gym);
        moved.StatusCode.ShouldBe(HttpStatusCode.OK);

        return gym;
    }

    private static async Task<Guid> RequestIdAsync(Gym gym)
    {
        var trainers = await GetJsonAsync(gym.Client, "/api/site/coaching/trainers", gym.MemberToken);
        var trainerId = trainers.EnumerateArray().Single(trainer => trainer.GetProperty("fullName").GetString() == "رضا محمدی")
            .GetProperty("trainerId").GetGuid();
        using var asked = await SendJsonAsync(gym, $"{MyTrainerPath}/request", new { trainerId }, gym.MemberToken);
        asked.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await asked.ReadJsonAsync()).GetProperty("request").GetProperty("requestId").GetGuid();
    }

    private static Task<HttpResponseMessage> MoveAsync(Gym gym, string? token = null) =>
        gym.Client.SendAsync(
            Send(HttpMethod.Post, $"{StudentsPath}/{gym.MemberId}/past", token ?? gym.TrainerToken),
            TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> BringBackAsync(Gym gym, string? token = null) =>
        gym.Client.SendAsync(
            Send(HttpMethod.Delete, $"{StudentsPath}/{gym.MemberId}/past", token ?? gym.TrainerToken),
            TestContext.Current.CancellationToken);

    /// <summary>Moves the link's only period <paramref name="daysBack"/> days back, as if accepted then.</summary>
    private async Task MovePeriodBackAsync(int daysBack)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE coaching_periods SET starts_on = starts_on - {daysBack}, ends_on = ends_on - {daysBack}",
            TestContext.Current.CancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"UPDATE trainer_links SET started_on = started_on - {daysBack}",
            TestContext.Current.CancellationToken);
    }

    private async Task<TrainerLink> LinkAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().TrainerLinks.AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static HttpRequestMessage Send(HttpMethod method, string path, string token) => new HttpRequestMessage(method, path).WithBearer(token);

    /// <summary>Posts <paramref name="body"/> as the trainer, or as <paramref name="token"/>'s account.</summary>
    private static Task<HttpResponseMessage> SendJsonAsync(Gym gym, string path, object body, string? token = null)
    {
        var request = Send(HttpMethod.Post, path, token ?? gym.TrainerToken);
        request.Content = JsonContent.Create(body);

        return gym.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string path, string token)
    {
        using var response = await client.SendAsync(Send(HttpMethod.Get, path, token), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await response.ReadJsonAsync();
    }

    private async Task<string> SignInAsync(HttpClient client, string phone)
    {
        using var signIn = await client.SignInWithCodeAsync(Fixture, phone);
        signIn.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await signIn.ReadJsonAsync()).GetProperty("access").GetProperty("accessToken").GetString()!;
    }

    private DateOnly Today()
    {
        using var scope = Fixture.CreateScope();

        return scope.ServiceProvider.GetRequiredService<IGymCalendar>().Today();
    }

    private async Task<Member> AddMemberAsync()
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = TestMembers.Seed("علی کریمی", MemberPhone);
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    private async Task AddTrainerAsync(string fullName, string phone)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Trainers.Add(Trainer.Create(fullName, phone, new DateOnly(2026, 10, 1)).Value);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private sealed record Gym(HttpClient Client, string TrainerToken, string MemberToken, Guid MemberId);
}
