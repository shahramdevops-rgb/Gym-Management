using Gym.Domain.Bookings;
using Gym.Domain.Timetables;

namespace Gym.Domain.Tests.Bookings;

/// <summary>Students in the trainer's sessions (BUSINESS_RULES.md §15 <i>Students in sessions</i>): the places, the room, and a change's warning.</summary>
public sealed class BookingRulesTests
{
    private static readonly Guid TrainerId = Guid.CreateVersion7();

    private static readonly Guid LinkId = Guid.CreateVersion7();

    private static readonly Guid MemberId = Guid.CreateVersion7();

    /// <summary>A Saturday.</summary>
    internal static readonly DateOnly Today = new(2026, 10, 31);

    private static readonly TimeOnly Noon = new(12, 0);

    private static readonly IReadOnlyDictionary<Guid, DateOnly> NoLinkEnded = new Dictionary<Guid, DateOnly>();

    // ---- The weekly sessions of a fixed schedule ----

    [Fact]
    public void CheckSlots_DifferentDaysAndTimes_Succeeds()
    {
        BookingRules.CheckSlots([Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13), Slot(DayOfWeek.Saturday, 17)]).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void CheckSlots_None_FailsWithScheduleWithoutSessions()
    {
        BookingRules.CheckSlots([]).Error.ShouldBe(BookingErrors.ScheduleWithoutSessions);
    }

    [Fact]
    public void CheckSlots_TheSameTwice_FailsWithDuplicateSlot()
    {
        BookingRules.CheckSlots([Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Saturday, 13)]).Error.ShouldBe(BookingErrors.DuplicateSlot);
    }

    [Fact]
    public void CheckSlots_TheSameTimesOnTwoDays_Succeeds()
    {
        BookingRules.CheckSlots([Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Sunday, 13)]).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(7, 13, 0, 14, 0)]
    [InlineData(6, 13, 3, 14, 0)]
    [InlineData(6, 14, 0, 13, 0)]
    [InlineData(6, 6, 0, 7, 0)]
    [InlineData(6, 21, 30, 22, 30)]
    public void CheckSlots_ABadDayOrTime_FailsWithInvalidSlot(int day, int startHour, int startMinute, int endHour, int endMinute)
    {
        var slot = new WeeklySlot((DayOfWeek)day, new TimeOnly(startHour, startMinute), new TimeOnly(endHour, endMinute));

        BookingRules.CheckSlots([slot]).Error.ShouldBe(BookingErrors.InvalidSlot);
    }

    [Fact]
    public void CheckSlots_MoreThanTheWeekHolds_FailsWithTooManySlots()
    {
        var slots = Enum.GetValues<DayOfWeek>()
            .SelectMany(day => Enumerable.Range(0, TimetableRules.MaxSessionsPerDay + 1).Select(i => new WeeklySlot(day, new TimeOnly(1, 0).AddMinutes(i * 5), new TimeOnly(23, 0))))
            .ToList();

        BookingRules.CheckSlots(slots).Error.ShouldBe(BookingErrors.TooManySlots);
    }

    // ---- Started ----

    [Theory]
    [InlineData(-1, 23, false)]
    [InlineData(0, 12, false)]
    [InlineData(0, 13, true)]
    [InlineData(1, 0, true)]
    public void HasStarted_ComparesTheDateThenTheStart(int daysFromToday, int startHour, bool open)
    {
        BookingRules.HasStarted(Today.AddDays(daysFromToday), new TimeOnly(startHour, 0), Today, Noon).ShouldBe(!open);
    }

    // ---- The places ----

    [Fact]
    public void Places_AWeeklySession_IsEverySuchDayOfTheSchedule()
    {
        var schedule = Schedule(Today, Today.AddDays(20), Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 9));

        var places = BookingRules.Places(Today, Today.AddDays(30), [schedule], NoLinkEnded, [], []);

        places.Select(place => (place.Date, place.Start.Hour)).ShouldBe(
        [
            (Today, 13), (Today.AddDays(2), 9), (Today.AddDays(7), 13), (Today.AddDays(9), 9), (Today.AddDays(14), 13), (Today.AddDays(16), 9),
        ]);
        places.ShouldAllBe(place => place.ScheduleId == schedule.Id && !place.IsMoved && place.TrainerId == TrainerId && place.MemberId == MemberId);
    }

    [Fact]
    public void Places_OnlyTheDatesAskedFor()
    {
        var schedule = Schedule(Today, Today.AddDays(20), Slot(DayOfWeek.Saturday, 13));

        BookingRules.Places(Today.AddDays(1), Today.AddDays(7), [schedule], NoLinkEnded, [], [])
            .Select(place => place.Date).ShouldBe([Today.AddDays(7)]);
    }

    [Fact]
    public void Places_ADateSkipped_IsLeftOut()
    {
        var schedule = Schedule(Today, Today.AddDays(14), Slot(DayOfWeek.Saturday, 13));
        var skip = SessionSkip.Create(Place(schedule, Today.AddDays(7), 13), SkipReason.Left, Today, Noon).Value;

        BookingRules.Places(Today, Today.AddDays(14), [schedule], NoLinkEnded, [skip], [])
            .Select(place => place.Date).ShouldBe([Today, Today.AddDays(14)]);
    }

    [Fact]
    public void Places_ADateMovedTo_IsIn()
    {
        var booking = Booking(Today.AddDays(1), 17);

        var place = BookingRules.Places(Today, Today.AddDays(7), [], NoLinkEnded, [], [booking]).ShouldHaveSingleItem();

        place.IsMoved.ShouldBeTrue();
        place.BookingId.ShouldBe(booking.Id);
        place.Date.ShouldBe(Today.AddDays(1));
    }

    [Fact]
    public void Places_ALinkThatEnded_StopsAfterItsLastDay()
    {
        var schedule = Schedule(Today, Today.AddDays(14), Slot(DayOfWeek.Saturday, 13));
        var booking = Booking(Today.AddDays(8), 17);
        var ended = new Dictionary<Guid, DateOnly> { [LinkId] = Today.AddDays(7) };

        BookingRules.Places(Today, Today.AddDays(14), [schedule], ended, [], [booking])
            .Select(place => place.Date).ShouldBe([Today, Today.AddDays(7)]);
    }

    [Fact]
    public void Places_TheSameSessionTwice_IsOnePlace()
    {
        var schedule = Schedule(Today, Today, Slot(DayOfWeek.Saturday, 13));

        BookingRules.Places(Today, Today, [schedule], NoLinkEnded, [], [Booking(Today, 13)]).ShouldHaveSingleItem().ScheduleId.ShouldBe(schedule.Id);
    }

    // ---- The room ----

    [Fact]
    public void Fit_RoomOnEveryDate_HoldsThemAllWithNoneFull()
    {
        var schedule = Schedule(Today, Today.AddDays(13), Slot(DayOfWeek.Saturday, 13));
        var places = BookingRules.Places(Today, Today.AddDays(13), [schedule], NoLinkEnded, [], []);

        var fit = BookingRules.Fit(schedule, places.ToList(), [], [], _ => [Session(13, 2)], Today, Noon).Value;

        fit.Held.Count.ShouldBe(2);
        fit.Full.ShouldBeEmpty();
    }

    [Fact]
    public void Fit_ADateWithNoRoomForOneMore_IsFull()
    {
        var schedule = Schedule(Today, Today.AddDays(13), Slot(DayOfWeek.Saturday, 13));
        var other = OtherSchedule(Today.AddDays(7), Today.AddDays(7), Slot(DayOfWeek.Saturday, 13));
        var places = BookingRules.Places(Today, Today.AddDays(13), [schedule, other], NoLinkEnded, [], []);

        var fit = BookingRules.Fit(schedule, places.ToList(), [], [], _ => [Session(13, 1)], Today, Noon).Value;

        fit.Full.ShouldHaveSingleItem().Date.ShouldBe(Today.AddDays(7));
    }

    [Fact]
    public void Fit_ADateWithoutTheSession_IsPassedOver()
    {
        var schedule = Schedule(Today, Today.AddDays(13), Slot(DayOfWeek.Saturday, 13));
        var places = BookingRules.Places(Today, Today.AddDays(13), [schedule], NoLinkEnded, [], []);

        var fit = BookingRules.Fit(schedule, places.ToList(), [], [], date => date == Today ? [] : [Session(13, 5)], Today, Noon).Value;

        fit.Held.ShouldHaveSingleItem().Date.ShouldBe(Today.AddDays(7));
        fit.PassedOver.ShouldHaveSingleItem().Date.ShouldBe(Today);
    }

    [Fact]
    public void Fit_TodaysSessionThatHasStarted_IsPassedOverNotFull()
    {
        var schedule = Schedule(Today, Today.AddDays(13), Slot(DayOfWeek.Saturday, 11));
        var other = OtherSchedule(Today, Today, Slot(DayOfWeek.Saturday, 11));
        var places = BookingRules.Places(Today, Today.AddDays(13), [schedule, other], NoLinkEnded, [], []);

        var fit = BookingRules.Fit(schedule, places.ToList(), [], [], _ => [Session(11, 1)], Today, Noon).Value;

        fit.PassedOver.ShouldHaveSingleItem().Date.ShouldBe(Today);
        fit.Full.ShouldBeEmpty();
        fit.Held.ShouldHaveSingleItem().Date.ShouldBe(Today.AddDays(7));
    }

    [Fact]
    public void Fit_AWeeklySessionStartedTodayAndNotOnLaterDates_IsStillTheTrainers()
    {
        var schedule = Schedule(Today, Today, Slot(DayOfWeek.Saturday, 11));
        var places = BookingRules.Places(Today, Today, [schedule], NoLinkEnded, [], []);

        var fit = BookingRules.Fit(schedule, places.ToList(), [], [], _ => [Session(11, 5)], Today, Noon);

        fit.IsSuccess.ShouldBeTrue();
        fit.Value.Held.ShouldBeEmpty();
    }

    [Fact]
    public void Fit_AWeeklySessionOnNoneOfItsDates_FailsWithNoSuchSession()
    {
        var schedule = Schedule(Today, Today.AddDays(13), Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Saturday, 17));
        var places = BookingRules.Places(Today, Today.AddDays(13), [schedule], NoLinkEnded, [], []);

        BookingRules.Fit(schedule, places.ToList(), [], [], _ => [Session(13, 5)], Today, Noon).Error.ShouldBe(BookingErrors.NoSuchSession);
    }

    // ---- A change of the schedule, from now ----

    [Fact]
    public void StartedToday_OnlyTodaysStartedSessionsOfASchedule()
    {
        var schedule = Schedule(Today, Today.AddDays(7), Slot(DayOfWeek.Saturday, 11), Slot(DayOfWeek.Saturday, 13));
        var places = BookingRules.Places(Today, Today.AddDays(7), [schedule], NoLinkEnded, [], [Booking(Today, 15)]).ToList();
        places.Add(Place(schedule, Today, 10) with { ScheduleId = null, BookingId = Guid.CreateVersion7(), By = BookedBy.Member });

        var started = BookingRules.StartedToday(places, Today, Noon);

        started.ShouldHaveSingleItem().Start.ShouldBe(new TimeOnly(11, 0));
    }

    [Fact]
    public void HandOver_AStartedSessionTheNewScheduleHasToo_StaysInItAndIsNotPassedOver()
    {
        var old = Schedule(Today, Today, Slot(DayOfWeek.Saturday, 11));
        var renewed = Schedule(Today, Today.AddDays(7), Slot(DayOfWeek.Saturday, 11));

        var handOver = BookingRules.HandOver([Place(old, Today, 11)], [Place(renewed, Today, 11)]);

        handOver.PassOver.ShouldBeEmpty();
        handOver.Keep.ShouldBeEmpty();
    }

    [Fact]
    public void HandOver_AStartedSessionTheNewScheduleHasNot_IsKept()
    {
        var old = Schedule(Today, Today, Slot(DayOfWeek.Saturday, 11));
        var renewed = Schedule(Today, Today.AddDays(7), Slot(DayOfWeek.Saturday, 10));

        var handOver = BookingRules.HandOver([Place(old, Today, 11)], [Place(renewed, Today, 10)]);

        handOver.Keep.ShouldHaveSingleItem().Start.ShouldBe(new TimeOnly(11, 0));
        handOver.PassOver.ShouldHaveSingleItem().Start.ShouldBe(new TimeOnly(10, 0));
    }

    [Fact]
    public void HandOver_TheScheduleJustEnds_KeepsEveryStartedSession()
    {
        var old = Schedule(Today, Today, Slot(DayOfWeek.Saturday, 10), Slot(DayOfWeek.Saturday, 11));

        var handOver = BookingRules.HandOver([Place(old, Today, 10), Place(old, Today, 11)], passedOver: []);

        handOver.Keep.Count.ShouldBe(2);
        handOver.PassOver.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-1, 23, true)]
    [InlineData(0, 12, true)]
    [InlineData(0, 13, false)]
    [InlineData(1, 1, false)]
    public void HasEnded_BeforeOrAtItsEnd(int daysFromToday, int endHour, bool ended)
    {
        BookingRules.HasEnded(Today.AddDays(daysFromToday), new TimeOnly(endHour, 0), Today, Noon).ShouldBe(ended);
    }

    // ---- Moving a date, or taking back «نمی‌آیم» ----

    [Fact]
    public void CheckJoin_ASessionWithRoom_Succeeds()
    {
        BookingRules.CheckJoin(MemberId, Today.AddDays(1), Session(13, 1), [], [], Today.AddDays(7), Today, Noon).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(8)]
    public void CheckJoin_BeforeTodayOrAfterTheScheduleEnds_FailsWithMoveOutOfSchedule(int daysFromToday)
    {
        BookingRules.CheckJoin(MemberId, Today.AddDays(daysFromToday), Session(13, 5), [], [], Today.AddDays(7), Today, Noon)
            .Error.ShouldBe(BookingErrors.MoveOutOfSchedule);
    }

    [Fact]
    public void CheckJoin_NoSuchSession_FailsWithNoSuchSession()
    {
        BookingRules.CheckJoin(MemberId, Today.AddDays(1), target: null, [], [], Today.AddDays(7), Today, Noon).Error.ShouldBe(BookingErrors.NoSuchSession);
    }

    [Fact]
    public void CheckJoin_StartedToday_FailsWithSessionStarted()
    {
        BookingRules.CheckJoin(MemberId, Today, Session(11, 5), [], [], Today.AddDays(7), Today, Noon).Error.ShouldBe(BookingErrors.SessionStarted);
    }

    [Fact]
    public void CheckJoin_AlreadyInIt_FailsWithAlreadyInSession()
    {
        var places = BookingRules.Places(Today, Today, [Schedule(Today, Today, Slot(DayOfWeek.Saturday, 13))], NoLinkEnded, [], []);

        BookingRules.CheckJoin(MemberId, Today, Session(13, 5), places.ToList(), [], Today.AddDays(7), Today, Noon).Error.ShouldBe(BookingErrors.AlreadyInSession);
    }

    [Fact]
    public void CheckJoin_NoRoom_FailsWithSessionFull()
    {
        var other = OtherSchedule(Today, Today, Slot(DayOfWeek.Saturday, 13));
        var places = BookingRules.Places(Today, Today, [other], NoLinkEnded, [], []);

        BookingRules.CheckJoin(MemberId, Today, Session(13, 1), places.ToList(), [], Today.AddDays(7), Today, Noon).Error.ShouldBe(BookingErrors.SessionFull);
    }

    // ---- A change of the timetable ----

    [Fact]
    public void Impact_ASessionWithStudentsRemoved_IsTouchedAsRemoved()
    {
        var places = BookingRules.Places(Today, Today.AddDays(7), [Schedule(Today, Today.AddDays(7), Slot(DayOfWeek.Saturday, 13))], NoLinkEnded, [], []);

        var touched = BookingRules.Impact(places.ToList(), [], _ => [Session(13, 5), Session(17, 5)], date => date == Today ? [Session(17, 5)] : [Session(13, 5)]);

        var session = touched.ShouldHaveSingleItem();
        session.Date.ShouldBe(Today);
        session.Removed.ShouldBeTrue();
        session.Students.ShouldBe([MemberId]);
    }

    [Fact]
    public void Impact_AStudentMovedIn_IsInTheSessionButNotOnSchedule()
    {
        var other = OtherSchedule(Today, Today, Slot(DayOfWeek.Saturday, 13));
        var places = BookingRules.Places(Today, Today, [other], NoLinkEnded, [], [Booking(Today, 13)]);

        var touched = BookingRules.Impact(places.ToList(), [], _ => [Session(13, 5)], _ => []);

        var session = touched.ShouldHaveSingleItem();
        session.Students.ShouldBe([other.MemberId, MemberId], ignoreOrder: true);
        session.OnSchedule.ShouldBe([other.MemberId]);
    }

    [Fact]
    public void Impact_ACapacityBelowItsStudents_IsTouchedNotRemoved()
    {
        var places = BookingRules.Places(Today, Today, [
            Schedule(Today, Today, Slot(DayOfWeek.Saturday, 13)),
            OtherSchedule(Today, Today, Slot(DayOfWeek.Saturday, 13)),
        ], NoLinkEnded, [], []);

        var touched = BookingRules.Impact(places.ToList(), [], _ => [Session(13, 5)], _ => [Session(13, 1)]);

        var session = touched.ShouldHaveSingleItem();
        session.Removed.ShouldBeFalse();
        session.Students.Count.ShouldBe(2);
    }

    [Fact]
    public void Impact_RoomStillEnoughOrNoStudents_TouchesNothing()
    {
        var places = BookingRules.Places(Today, Today, [Schedule(Today, Today, Slot(DayOfWeek.Saturday, 13))], NoLinkEnded, [], []);

        BookingRules.Impact(places.ToList(), [], _ => [Session(13, 5), Session(17, 5)], _ => [Session(13, 1)]).ShouldBeEmpty();
    }

    [Fact]
    public void Impact_OnlyTheVipLabelChanged_TouchesNothing()
    {
        var places = BookingRules.Places(Today, Today, [Schedule(Today, Today, Slot(DayOfWeek.Saturday, 13))], NoLinkEnded, [], []);

        BookingRules.Impact(places.ToList(), [], _ => [Session(13, 5)], _ => [Session(13, 5) with { IsVip = true }]).ShouldBeEmpty();
    }

    // ---- The student picks their sessions (15.6d) ----

    [Fact]
    public void CheckSelfPick_UpToTheNumberOnePerDay_Succeeds()
    {
        BookingRules.CheckSelfPick([Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 17)], perWeek: 2).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void CheckSelfPick_MoreThanTheNumber_FailsWithSelfPickTooMany()
    {
        BookingRules.CheckSelfPick([Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13)], perWeek: 1)
            .Error.ShouldBe(BookingErrors.SelfPickTooMany);
    }

    [Fact]
    public void CheckSelfPick_TwoOnOneDay_FailsWithSelfPickOnePerDay()
    {
        BookingRules.CheckSelfPick([Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Saturday, 17)], perWeek: 3)
            .Error.ShouldBe(BookingErrors.SelfPickOnePerDay);
    }

    [Fact]
    public void CheckSelfPick_TheSameSessionTwice_FailsAsASchedulesWould()
    {
        BookingRules.CheckSelfPick([Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Saturday, 13)], perWeek: 3)
            .Error.ShouldBe(BookingErrors.DuplicateSlot);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(5, true)]
    [InlineData(-1, false)]
    public void PeriodRuns_ItsLastDayStillCounts(int lastDayFromToday, bool runs)
    {
        BookingRules.PeriodRuns(Today.AddDays(lastDayFromToday), Today).ShouldBe(runs);
    }

    [Fact]
    public void PeriodRuns_NoPeriod_IsFalse()
    {
        BookingRules.PeriodRuns(periodEndsOn: null, Today).ShouldBeFalse();
    }

    [Fact]
    public void SelfPickEndsOn_PeriodWithinTheTimetable_IsItsLastDay()
    {
        BookingRules.SelfPickEndsOn(Today.AddDays(20), Today).ShouldBe(Today.AddDays(20));
    }

    [Fact]
    public void SelfPickEndsOn_PeriodPastTheTimetable_IsTheTimetablesLastDay()
    {
        BookingRules.SelfPickEndsOn(Today.AddDays(200), Today).ShouldBe(TimetableRules.LastDay(Today));
    }

    [Fact]
    public void WithDatesLeft_AWeekOrMoreLeft_KeepsEverySlot()
    {
        WeeklySlot[] picked = [Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13), Slot(DayOfWeek.Wednesday, 17)];

        BookingRules.WithDatesLeft(picked, Today, Today.AddDays(6)).ShouldBe(picked);
    }

    [Fact]
    public void WithDatesLeft_ConfirmedInThePeriodsLastWeek_LeavesOutADayThatNoLongerComes()
    {
        // Today is a Saturday: confirmed the next day, a Sunday, with the period ending on Wednesday.
        var sunday = Today.AddDays(1);
        var wednesday = Today.AddDays(4);

        BookingRules.WithDatesLeft([Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13)], sunday, wednesday)
            .ShouldBe([Slot(DayOfWeek.Monday, 13)]);
    }

    [Fact]
    public void WithDatesLeft_TodayIsTheLastDay_KeepsOnlyTodaysDay()
    {
        BookingRules.WithDatesLeft([Slot(DayOfWeek.Saturday, 17), Slot(DayOfWeek.Sunday, 13)], Today, Today)
            .ShouldBe([Slot(DayOfWeek.Saturday, 17)]);
    }

    [Fact]
    public void SelfPickChoices_EverySessionWithADate_IsOfferedFreeByDayThenTime()
    {
        var choices = BookingRules.SelfPickChoices(
            [Slot(DayOfWeek.Monday, 13), Slot(DayOfWeek.Saturday, 17), Slot(DayOfWeek.Saturday, 13)],
            MemberId,
            [],
            [],
            _ => [Session(13, 5), Session(17, 5)],
            Today,
            Today.AddDays(13),
            Noon);

        // By DayOfWeek, as PlaceResponse's: the screen puts them in the gym's week.
        choices.ShouldBe(
        [
            new SelfPickChoice(Slot(DayOfWeek.Monday, 13), Full: false),
            new SelfPickChoice(Slot(DayOfWeek.Saturday, 13), Full: false),
            new SelfPickChoice(Slot(DayOfWeek.Saturday, 17), Full: false),
        ]);
    }

    [Fact]
    public void SelfPickChoices_OneDateFullOfOthers_IsFull()
    {
        var other = OtherSchedule(Today, Today.AddDays(13), Slot(DayOfWeek.Monday, 13));
        // The second Monday has room for one: the other student fills it.
        var choices = BookingRules.SelfPickChoices(
            [Slot(DayOfWeek.Monday, 13)],
            MemberId,
            [Place(other, Today.AddDays(9), 13)],
            [],
            date => [Session(13, date == Today.AddDays(9) ? 1 : 5)],
            Today,
            Today.AddDays(13),
            Noon);

        choices.ShouldBe([new SelfPickChoice(Slot(DayOfWeek.Monday, 13), Full: true)]);
    }

    [Fact]
    public void SelfPickChoices_TheStudentsOwnPlace_DoesNotFillIt()
    {
        var own = Schedule(Today, Today.AddDays(13), Slot(DayOfWeek.Monday, 13));
        var choices = BookingRules.SelfPickChoices(
            [Slot(DayOfWeek.Monday, 13)],
            MemberId,
            [Place(own, Today.AddDays(2), 13)],
            [],
            _ => [Session(13, 1)],
            Today,
            Today.AddDays(13),
            Noon);

        choices.ShouldBe([new SelfPickChoice(Slot(DayOfWeek.Monday, 13), Full: false)]);
    }

    [Fact]
    public void SelfPickChoices_TodaysStartedSessionFull_IsPassedOver()
    {
        // Today is a Saturday: its 9:00 has started at noon and its full date is not counted.
        var other = OtherSchedule(Today, Today, Slot(DayOfWeek.Saturday, 9));
        var choices = BookingRules.SelfPickChoices(
            [Slot(DayOfWeek.Saturday, 9)],
            MemberId,
            [Place(other, Today, 9)],
            [],
            _ => [Session(9, 1)],
            Today,
            Today.AddDays(13),
            Noon);

        choices.ShouldBe([new SelfPickChoice(Slot(DayOfWeek.Saturday, 9), Full: false)]);
    }

    [Fact]
    public void SelfPickChoices_ASessionWithNoDateLeft_IsNotOffered()
    {
        // Mondays are a holiday over the whole range: nothing to come to.
        var choices = BookingRules.SelfPickChoices(
            [Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13)],
            MemberId,
            [],
            [],
            date => date.DayOfWeek == DayOfWeek.Monday ? [] : [Session(13, 5)],
            Today,
            Today.AddDays(13),
            Noon);

        choices.ShouldBe([new SelfPickChoice(Slot(DayOfWeek.Saturday, 13), Full: false)]);
    }

    // ---- A pick holds its places while it waits (15.6g) ----

    [Fact]
    public void WaitingPlaces_APick_HoldsItsSessionsFromTodayToThePeriodsLastDay()
    {
        var waiting = BookingRules.WaitingPlaces(
            Today, Today.AddDays(27), [Pick(MemberId, Today.AddDays(9), Slot(DayOfWeek.Saturday, 13), Slot(DayOfWeek.Monday, 13))], [], Today, Noon);

        // Saturday 13:00 today is still to come at noon; Monday the 9th day is the period's last.
        waiting.Select(place => place.Date).ShouldBe([Today, Today.AddDays(2), Today.AddDays(7), Today.AddDays(9)]);
        waiting.ShouldAllBe(place => place.MemberId == MemberId && place.Start == new TimeOnly(13, 0));
    }

    [Fact]
    public void WaitingPlaces_PeriodPastTheTimetable_HoldsNothingAfterItsLastDay()
    {
        var lastDay = TimetableRules.LastDay(Today);

        BookingRules.WaitingPlaces(Today, lastDay.AddDays(30), [Pick(MemberId, Today.AddDays(400), Slot(DayOfWeek.Saturday, 13))], [], Today, Noon)
            .Max(place => place.Date).ShouldBeLessThanOrEqualTo(lastDay);
    }

    [Fact]
    public void WaitingPlaces_TodaysStartedSession_IsNotHeld()
    {
        BookingRules.WaitingPlaces(Today, Today, [Pick(MemberId, Today.AddDays(9), Slot(DayOfWeek.Saturday, 11))], [], Today, Noon).ShouldBeEmpty();
    }

    [Fact]
    public void WaitingPlaces_PeriodOver_HoldsNothing()
    {
        BookingRules.WaitingPlaces(Today, Today.AddDays(27), [Pick(MemberId, Today.AddDays(-1), Slot(DayOfWeek.Saturday, 13))], [], Today, Noon).ShouldBeEmpty();
    }

    [Fact]
    public void WaitingPlaces_WhereTheStudentAlreadyIs_AreNotHeldTwice()
    {
        var program = Schedule(Today, Today.AddDays(6), Slot(DayOfWeek.Saturday, 13));

        BookingRules.WaitingPlaces(
                Today, Today.AddDays(13), [Pick(MemberId, Today.AddDays(13), Slot(DayOfWeek.Saturday, 13))], [Place(program, Today, 13)], Today, Noon)
            .ShouldHaveSingleItem().Date.ShouldBe(Today.AddDays(7));
    }

    [Fact]
    public void Fit_ADateAnothersPickHolds_IsFullAndSaysHowManyWait()
    {
        var schedule = Schedule(Today, Today.AddDays(13), Slot(DayOfWeek.Saturday, 13));
        var places = BookingRules.Places(Today, Today.AddDays(13), [schedule], NoLinkEnded, [], []);

        var fit = BookingRules.Fit(schedule, places.ToList(), [Held(Guid.CreateVersion7(), Today.AddDays(7), 13)], [], _ => [Session(13, 1)], Today, Noon).Value;

        fit.Full.ShouldBe([new FullSession(Today.AddDays(7), new TimeOnly(13, 0), new TimeOnly(14, 0), Waiting: 1)]);
    }

    [Fact]
    public void Fit_TheStudentsOwnPick_TakesNoRoomFromThem()
    {
        var schedule = Schedule(Today, Today, Slot(DayOfWeek.Saturday, 13));
        var places = BookingRules.Places(Today, Today, [schedule], NoLinkEnded, [], []);

        BookingRules.Fit(schedule, places.ToList(), [Held(MemberId, Today, 13)], [], _ => [Session(13, 1)], Today, Noon).Value.Full.ShouldBeEmpty();
    }

    [Fact]
    public void Fit_ADateTheStudentWasInAlready_IsNotFullForAnothersPick()
    {
        // Room for one, and a pick holds both Saturdays: the student was in the first one before.
        var schedule = Schedule(Today, Today.AddDays(13), Slot(DayOfWeek.Saturday, 13));
        var places = BookingRules.Places(Today, Today.AddDays(13), [schedule], NoLinkEnded, [], []);
        var before = Schedule(Today, Today, Slot(DayOfWeek.Saturday, 13));
        var other = Guid.CreateVersion7();

        var fit = BookingRules.Fit(
            schedule, places.ToList(), [Held(other, Today, 13), Held(other, Today.AddDays(7), 13)], [Place(before, Today, 13)], _ => [Session(13, 1)], Today, Noon).Value;

        fit.Full.ShouldHaveSingleItem().Date.ShouldBe(Today.AddDays(7));
    }

    [Fact]
    public void CheckJoin_TheLastPlaceHeldByAnothersPick_FailsWithSessionFull()
    {
        BookingRules.CheckJoin(MemberId, Today, Session(13, 1), [], [Held(Guid.CreateVersion7(), Today, 13)], Today.AddDays(7), Today, Noon)
            .Error.ShouldBe(BookingErrors.SessionFull);
    }

    [Fact]
    public void CheckJoin_TheLastPlaceHeldByTheirOwnPick_Succeeds()
    {
        BookingRules.CheckJoin(MemberId, Today, Session(13, 1), [], [Held(MemberId, Today, 13)], Today.AddDays(7), Today, Noon)
            .IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void SelfPickChoices_OneDateHeldByAPick_IsFullForTheOthersOnly(bool own, bool full)
    {
        var choices = BookingRules.SelfPickChoices(
            [Slot(DayOfWeek.Monday, 13)],
            MemberId,
            [],
            [Held(own ? MemberId : Guid.CreateVersion7(), Today.AddDays(9), 13)],
            _ => [Session(13, 1)],
            Today,
            Today.AddDays(13),
            Noon);

        choices.ShouldBe([new SelfPickChoice(Slot(DayOfWeek.Monday, 13), full)]);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(9, true)]
    public void SelfPickChoices_AnothersPick_FillsOnlyADateTheStudentIsNotInAlready(int heldAfterDays, bool full)
    {
        // The student is in the first Monday, two days from now, and not in the second.
        var own = Schedule(Today, Today.AddDays(6), Slot(DayOfWeek.Monday, 13));
        var choices = BookingRules.SelfPickChoices(
            [Slot(DayOfWeek.Monday, 13)],
            MemberId,
            [Place(own, Today.AddDays(2), 13)],
            [Held(Guid.CreateVersion7(), Today.AddDays(heldAfterDays), 13)],
            _ => [Session(13, 1)],
            Today,
            Today.AddDays(13),
            Noon);

        choices.ShouldBe([new SelfPickChoice(Slot(DayOfWeek.Monday, 13), full)]);
    }

    [Fact]
    public void Impact_ASessionOnlyAPickHolds_IsTouchedWithNoStudents()
    {
        var waiting = Guid.CreateVersion7();

        var touched = BookingRules.Impact([], [Held(waiting, Today, 13)], _ => [Session(13, 5)], _ => []);

        var session = touched.ShouldHaveSingleItem();
        session.Removed.ShouldBeTrue();
        session.Students.ShouldBeEmpty();
        session.Waiting.ShouldBe([waiting]);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public void Impact_ACapacityForTheStudentsAndThoseWaiting_IsTouchedOnlyBelowBoth(int capacity, bool touched)
    {
        var places = BookingRules.Places(Today, Today, [Schedule(Today, Today, Slot(DayOfWeek.Saturday, 13))], NoLinkEnded, [], []);

        BookingRules.Impact(places.ToList(), [Held(Guid.CreateVersion7(), Today, 13)], _ => [Session(13, 5)], _ => [Session(13, capacity)])
            .Any().ShouldBe(touched);
    }

    // ---- Helpers ----

    private static WaitingPick Pick(Guid memberId, DateOnly periodEndsOn, params WeeklySlot[] slots) => new(memberId, periodEndsOn, slots);

    private static WaitingPlace Held(Guid memberId, DateOnly date, int hour) => new(memberId, date, new TimeOnly(hour, 0), new TimeOnly(hour + 1, 0));

    internal static WeeklySlot Slot(DayOfWeek day, int hour) => new(day, new TimeOnly(hour, 0), new TimeOnly(hour + 1, 0));

    private static PlannedSession Session(int hour, int capacity) => new(new TimeOnly(hour, 0), new TimeOnly(hour + 1, 0), capacity);

    private static FixedSchedule Schedule(DateOnly startsOn, DateOnly endsOn, params WeeklySlot[] slots) =>
        FixedSchedule.Create(TrainerId, MemberId, LinkId, startsOn, endsOn, slots, Today).Value;

    /// <summary>Another student's, under a link of their own.</summary>
    private static FixedSchedule OtherSchedule(DateOnly startsOn, DateOnly endsOn, WeeklySlot slot) =>
        FixedSchedule.Create(TrainerId, Guid.CreateVersion7(), Guid.CreateVersion7(), startsOn, endsOn, [slot], Today).Value;

    private static BookedPlace Place(FixedSchedule schedule, DateOnly date, int hour) =>
        new(TrainerId, schedule.MemberId, date, new TimeOnly(hour, 0), new TimeOnly(hour + 1, 0), schedule.Id, BookingId: null, By: null);

    private static SessionBooking Booking(DateOnly date, int hour) =>
        SessionBooking.Create(TrainerId, MemberId, LinkId, date, new TimeOnly(hour, 0), new TimeOnly(hour + 1, 0), BookedBy.Member, Today, Noon).Value;
}
