import type { LastEntry } from "./api";
import {
  entryClosedSince,
  formatLastEntry,
  gymClock,
  lastEntryHours,
  lastEntryMinutes,
} from "./lastEntry";

// 2026-12-12 is a Saturday. Tehran is UTC+03:30, so 17:30 UTC is 21:00 there.
const saturdayNinePm: LastEntry = {
  saturday: "21:00:00",
  sunday: null,
  monday: null,
  tuesday: null,
  wednesday: null,
  thursday: null,
  friday: null,
  version: 3,
};

describe("gymClock", () => {
  it("GymClock_AnyComputerZone_ReadsTheDayAndTimeInTehran", () => {
    expect(gymClock(new Date("2026-12-12T17:31:00Z"))).toEqual({
      weekday: "saturday",
      time: "21:01",
    });
  });

  it("GymClock_AfterTehransMidnight_IsAlreadyTheNextDay", () => {
    // 20:40 UTC on Saturday is 00:10 on Sunday in Tehran.
    expect(gymClock(new Date("2026-12-12T20:40:00Z"))).toEqual({
      weekday: "sunday",
      time: "00:10",
    });
  });
});

describe("entryClosedSince", () => {
  it("EntryClosedSince_DuringTheLastEntryMinute_IsStillOpen", () => {
    expect(entryClosedSince(saturdayNinePm, new Date("2026-12-12T17:30:59Z"))).toBeNull();
  });

  it("EntryClosedSince_AMinuteAfter_IsClosedSinceThatTime", () => {
    expect(entryClosedSince(saturdayNinePm, new Date("2026-12-12T17:31:00Z"))).toEqual({
      weekday: "saturday",
      time: "21:00",
    });
  });

  it("EntryClosedSince_ADayWithNoLimit_IsAlwaysOpen", () => {
    // Sunday 23:00 in Tehran; Sunday is off.
    expect(entryClosedSince(saturdayNinePm, new Date("2026-12-13T19:30:00Z"))).toBeNull();
  });
});

describe("the boxes", () => {
  it("Hours_TwelveToTwentyTwo_AndMinutesInStepsOfFive", () => {
    expect(lastEntryHours).toEqual([
      "12",
      "13",
      "14",
      "15",
      "16",
      "17",
      "18",
      "19",
      "20",
      "21",
      "22",
    ]);
    expect(lastEntryMinutes[0]).toBe("00");
    expect(lastEntryMinutes[1]).toBe("05");
    expect(lastEntryMinutes.at(-1)).toBe("55");
    expect(lastEntryMinutes).toHaveLength(12);
  });

  it("FormatLastEntry_ApiTime_ShowsHoursAndMinutesInPersianDigits", () => {
    expect(formatLastEntry("21:05:00")).toBe("۲۱:۰۵");
  });
});
