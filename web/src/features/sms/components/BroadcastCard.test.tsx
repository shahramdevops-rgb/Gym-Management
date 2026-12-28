import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import {
  json,
  mockApi,
  owner,
  problem,
  session,
  signedInHandlers,
  staffUser,
  type Handler,
} from "@/test/mockApi";
import { membersPage, reza } from "@/test/members";
import { renderApp } from "@/test/renderApp";
import { sendingBroadcast, smsSettingsOn, stoppedBroadcast as stopped } from "@/test/sms";

import type { Broadcast, BroadcastGroupFigures, BroadcastPreview, SmsCredit } from "../api";

const groups: Record<string, BroadcastGroupFigures> = {
  ActiveMembers: { recipients: 120, longestFirstName: "عبدالرحمن" },
  MembersWithUsablePlan: { recipients: 45, longestFirstName: "علی" },
  PlanEnded: { recipients: 30, longestFirstName: "سارا" },
  OneMember: { recipients: 1, longestFirstName: "رضا" },
};

const preview: BroadcastPreview = {
  recipients: 120,
  longestMessageParts: 1,
  totalParts: 120,
  estimatedCostToman: 16200,
  sampleText: "عبدالرحمن عزیز، فردا تعطیل است.\nلغو11",
};

const credit: SmsCredit = { isTestMode: false, remainingToman: 125000, creditUsedUp: false };

function broadcastsPage(items: Broadcast[]) {
  return json(200, { items, page: 1, pageSize: 20, totalCount: items.length });
}

function ownerWith(extra: Record<string, Handler> = {}) {
  return mockApi({
    ...signedInHandlers(owner),
    "GET /api/sms/settings": () => json(200, smsSettingsOn),
    "GET /api/sms/credit": () => json(200, credit),
    "GET /api/sms/broadcasts/audience": (request) =>
      json(200, groups[new URL(request.url).searchParams.get("Audience")!]),
    "GET /api/sms/broadcasts": () => broadcastsPage([]),
    ...extra,
  });
}

function textBox() {
  return screen.getByLabelText("متن پیامک");
}

function sendButton() {
  return screen.getByRole("button", { name: "بررسی و ارسال" });
}

describe("BroadcastCard", () => {
  // ---- Writing ----

  it("BroadcastCard_Groups_ShowHowManyAreInEach", async () => {
    ownerWith();

    renderApp("/sms-settings", { session: session() });

    expect(await screen.findByText("(۱۲۰ نفر)")).toBeInTheDocument();
    expect(screen.getByText("(۴۵ نفر)")).toBeInTheDocument();
    expect(screen.getByRole("radio", { name: /همه اعضای فعال/ })).toBeChecked();
  });

  it("BroadcastCard_Typing_CountsWithTheLongestFirstNameInTheGroup", async () => {
    ownerWith();
    renderApp("/sms-settings", { session: session() });
    await screen.findByText("(۱۲۰ نفر)");

    fireEvent.change(textBox(), { target: { value: "ب".repeat(60) } });

    // «عبدالرحمن عزیز، » is 16 characters and «\nلغو11» 6: 179 are left of three parts' 201.
    expect(screen.getByText("۶۰ از ۱۷۹ نویسه · ۲ بخش")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("radio", { name: /اعضای دارای پلن/ }));
    expect(screen.getByText("۶۰ از ۱۸۵ نویسه · ۲ بخش")).toBeInTheDocument();
  });

  it("BroadcastCard_TooLongForThreeParts_CannotBeSent", async () => {
    ownerWith();
    renderApp("/sms-settings", { session: session() });
    await screen.findByText("(۱۲۰ نفر)");

    fireEvent.change(textBox(), { target: { value: "ب".repeat(180) } });

    expect(
      screen.getByText("متن بلند است: پیامک هر عضو باید در ۳ بخش جا شود."),
    ).toBeInTheDocument();
    expect(sendButton()).toBeDisabled();
  });

  it("BroadcastCard_PlanEnded_AsksForTheDaysAndSendsThem", async () => {
    const api = ownerWith({ "POST /api/sms/broadcasts/preview": () => json(200, preview) });
    renderApp("/sms-settings", { session: session() });
    await screen.findByText("(۳۰ نفر)");

    fireEvent.change(textBox(), { target: { value: "دلمان برایتان تنگ شده." } });
    fireEvent.click(screen.getByRole("radio", { name: /پلن تمام‌شده‌ها/ }));
    const days = screen.getByLabelText("در چند روز اخیر؟");
    expect(days).toHaveValue("۹۰");
    fireEvent.change(days, { target: { value: "" } });
    expect(screen.getByText("تعداد روز باید عددی از ۱ تا ۳۶۵۰ باشد.")).toBeInTheDocument();
    expect(sendButton()).toBeDisabled();

    fireEvent.change(days, { target: { value: "60" } });
    fireEvent.click(sendButton());

    expect(await screen.findByText(/پلن تمام‌شده‌های ۶۰ روز اخیر/)).toBeInTheDocument();
    expect(
      await api.requestsTo("POST", "/api/sms/broadcasts/preview")[0]!.clone().json(),
    ).toMatchObject({ audience: "PlanEnded", endedWithinDays: 60, memberId: null });
  });

  it("BroadcastCard_OneMember_WaitsForTheirNameAndSendsToThem", async () => {
    const api = ownerWith({
      "GET /api/members": () => membersPage([reza]),
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
      "POST /api/sms/broadcasts/preview": () => json(200, { ...preview, recipients: 1 }),
    });
    renderApp("/sms-settings", { session: session() });
    await screen.findByText("(۱۲۰ نفر)");

    fireEvent.change(textBox(), { target: { value: "کارتتان آماده است." } });
    fireEvent.click(screen.getByRole("radio", { name: /یک عضو/ }));
    expect(sendButton()).toBeDisabled();
    fireEvent.change(screen.getByLabelText("کدام عضو؟"), { target: { value: "رضا" } });
    fireEvent.click(await screen.findByRole("button", { name: /رضا احمدی/ }));
    expect(await screen.findByText("(۱ نفر)")).toBeInTheDocument();
    fireEvent.click(sendButton());

    expect(await screen.findByRole("dialog")).toHaveTextContent("به ۱ نفر (رضا احمدی)");
    expect(
      await api.requestsTo("POST", "/api/sms/broadcasts/preview")[0]!.clone().json(),
    ).toMatchObject({ audience: "OneMember", endedWithinDays: null, memberId: reza.id });
    // Choosing them never saved the settings form around the card.
    expect(api.requestsTo("PUT", "/api/sms/settings")).toHaveLength(0);
  });

  it("BroadcastCard_BroadcastOff_SaysSoAndCannotBeSent", async () => {
    ownerWith({
      "GET /api/sms/settings": () => json(200, { ...smsSettingsOn, broadcast: { enabled: false } }),
    });
    renderApp("/sms-settings", { session: session() });

    expect(await screen.findByText(/پیامک گروهی خاموش است/)).toBeInTheDocument();
    fireEvent.change(textBox(), { target: { value: "فردا تعطیل است." } });
    expect(sendButton()).toBeDisabled();
  });

  // ---- The confirmation ----

  it("BroadcastCard_Review_ShowsTheFiguresAndSendsOnlyAfterConfirming", async () => {
    const api = ownerWith({
      "POST /api/sms/broadcasts/preview": () => json(200, preview),
      "POST /api/sms/broadcasts": () => json(200, sendingBroadcast),
    });
    renderApp("/sms-settings", { session: session() });
    await screen.findByText("(۱۲۰ نفر)");

    fireEvent.change(textBox(), { target: { value: "  فردا تعطیل است.\r\n" } });
    fireEvent.click(sendButton());

    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText(/به ۱۲۰ نفر/)).toBeInTheDocument();
    expect(within(dialog).getByText("حدود ۱۶٬۲۰۰ تومان")).toBeInTheDocument();
    expect(within(dialog).getByLabelText("نمونهٔ پیامک")).toHaveTextContent(
      "عبدالرحمن عزیز، فردا تعطیل است.",
    );
    expect(await api.requestsTo("POST", "/api/sms/broadcasts/preview")[0]!.clone().json()).toEqual({
      text: "فردا تعطیل است.",
      audience: "ActiveMembers",
      endedWithinDays: null,
      memberId: null,
      discountCodeId: null,
    });
    expect(api.requestsTo("POST", "/api/sms/broadcasts")).toHaveLength(0);

    fireEvent.click(within(dialog).getByRole("button", { name: "بله، بفرست" }));

    expect(await screen.findByText(/پیامک گروهی در حال ارسال است/)).toBeInTheDocument();
    expect(api.requestsTo("POST", "/api/sms/broadcasts")).toHaveLength(1);
    expect(textBox()).toHaveValue("");
  });

  it("BroadcastCard_SavedButNotQueued_SaysItDidNotStartAndToContinueIt", async () => {
    ownerWith({
      "POST /api/sms/broadcasts/preview": () => json(200, preview),
      "POST /api/sms/broadcasts": () => json(200, { ...stopped, stopReason: "Error" }),
    });
    renderApp("/sms-settings", { session: session() });
    await screen.findByText("(۱۲۰ نفر)");

    fireEvent.change(textBox(), { target: { value: "فردا تعطیل است." } });
    fireEvent.click(sendButton());
    fireEvent.click(
      within(await screen.findByRole("dialog")).getByRole("button", { name: "بله، بفرست" }),
    );

    expect(await screen.findByText(/ارسالش شروع نشد \(خطای پیش‌بینی‌نشده\)/)).toBeInTheDocument();
    expect(screen.queryByText(/در حال ارسال است/)).not.toBeInTheDocument();
  });

  it("BroadcastCard_NothingChargedYet_SaysTheCostCannotBeEstimated", async () => {
    ownerWith({
      "POST /api/sms/broadcasts/preview": () => json(200, { ...preview, estimatedCostToman: null }),
    });
    renderApp("/sms-settings", { session: session() });
    await screen.findByText("(۱۲۰ نفر)");

    fireEvent.change(textBox(), { target: { value: "فردا تعطیل است." } });
    fireEvent.click(sendButton());

    expect(await screen.findByText(/برآورد نمی‌شود/)).toBeInTheDocument();
  });

  it("BroadcastCard_SendRefused_ShowsWhyInTheConfirmation", async () => {
    ownerWith({
      "POST /api/sms/broadcasts/preview": () => json(200, preview),
      "POST /api/sms/broadcasts": () => problem(422, "Notifications.OutsideSendingHours"),
    });
    renderApp("/sms-settings", { session: session() });
    await screen.findByText("(۱۲۰ نفر)");

    fireEvent.change(textBox(), { target: { value: "فردا تعطیل است." } });
    fireEvent.click(sendButton());
    fireEvent.click(await screen.findByRole("button", { name: "بله، بفرست" }));

    expect(
      await screen.findByText("پیامک فقط بین ساعت ۸:۰۰ تا ۲۲:۰۰ فرستاده می‌شود."),
    ).toBeInTheDocument();
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  // ---- The list ----

  it("BroadcastCard_StoppedBroadcast_ShowsWhyAndCanBeContinued", async () => {
    const api = ownerWith({
      "GET /api/sms/broadcasts": () => broadcastsPage([stopped]),
      "POST /api/sms/broadcasts/01990000-0000-7000-8000-0000000000c1/resume": () =>
        json(200, sendingBroadcast),
    });
    renderApp("/sms-settings", { session: session() });

    expect(await screen.findByText("متوقف شد")).toBeInTheDocument();
    expect(screen.getByText("اعتبار پنل تمام شد")).toBeInTheDocument();
    expect(screen.getByText(/فرستاده: ۴۰ · ناموفق: ۱/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "پیامک‌های این ارسال" })).toHaveAttribute(
      "href",
      "/sms?broadcast=01990000-0000-7000-8000-0000000000c1",
    );

    fireEvent.click(screen.getByRole("button", { name: "ادامه ارسال" }));
    expect(api.requestsTo("POST", `/api/sms/broadcasts/${stopped.id}/resume`)).toHaveLength(0);
    fireEvent.click(screen.getByRole("button", { name: "بله، ادامه بده" }));

    await waitFor(() =>
      expect(api.requestsTo("POST", `/api/sms/broadcasts/${stopped.id}/resume`)).toHaveLength(1),
    );
  });

  it("BroadcastCard_StoppedByItsCode_SaysWhichCodeAndGroup", async () => {
    ownerWith({
      "GET /api/sms/broadcasts": () =>
        broadcastsPage([
          {
            ...stopped,
            audience: "PlanEnded",
            endedWithinDays: 90,
            discountCode: "YALDA",
            stopReason: "CodeNotWorking",
          },
        ]),
    });
    renderApp("/sms-settings", { session: session() });

    const latest = await screen.findByRole("group", { name: /آخرین پیامک گروهی/ });
    expect(latest).toHaveTextContent("پلن تمام‌شده‌های ۹۰ روز اخیر · کد YALDA");
    expect(latest).toHaveTextContent("کد تخفیفش دیگر کار نمی‌کند");
  });

  it("BroadcastCard_LatestFinished_ShowsNoListOrStatus", async () => {
    const api = ownerWith({
      "GET /api/sms/broadcasts": () =>
        broadcastsPage([{ ...stopped, status: "Finished", stopReason: null }]),
    });
    renderApp("/sms-settings", { session: session() });

    await waitFor(() => expect(api.requestsTo("GET", "/api/sms/broadcasts")).toHaveLength(1));
    // The sent broadcasts are on «پیامک‌ها»; the card keeps only one that may still need the Owner.
    expect(screen.queryByText("فرستاده شد")).not.toBeInTheDocument();
    expect(screen.queryByText("پیامک‌های گروهی فرستاده‌شده")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "ادامه ارسال" })).not.toBeInTheDocument();
  });

  // ---- Who may open it ----

  it("BroadcastCard_StaffUser_SeesNoAccessMessage", async () => {
    const api = mockApi(signedInHandlers(staffUser));

    renderApp("/sms-settings", { session: session() });

    expect(await screen.findByText("اجازهٔ دسترسی به این بخش را ندارید.")).toBeInTheDocument();
    expect(api.requestsTo("GET", "/api/sms/broadcasts")).toHaveLength(0);
  });

  it("BroadcastCard_IsOneCardOfSmsSettingsWithNoPageOrMenuItemOfItsOwn", async () => {
    ownerWith();
    renderApp("/sms-settings", { session: session() });

    const card = within(await screen.findByRole("group", { name: "پیامک گروهی" }));
    expect(screen.getByRole("group", { name: "پیامک گروهی" })).toHaveAttribute("id", "broadcast");
    expect(card.getByRole("checkbox", { name: "روشن" })).toBeInTheDocument();
    expect(card.getByLabelText("متن پیامک")).toBeInTheDocument();
    expect(card.getByRole("button", { name: "بررسی و ارسال" })).toHaveAttribute("type", "button");
    const menu = within(screen.getByRole("navigation", { name: "منوی اصلی" }));
    expect(menu.queryByRole("link", { name: /پیامک گروهی/ })).not.toBeInTheDocument();
  });

  it("BroadcastCard_Typing_ShowsTheMessageWithTheLongestFirstName", async () => {
    ownerWith();
    renderApp("/sms-settings", { session: session() });
    const card = within(await screen.findByRole("group", { name: "پیامک گروهی" }));

    fireEvent.change(card.getByLabelText("متن پیامک"), { target: { value: "فردا تعطیل است." } });

    expect(card.getByRole("figure", { name: "پیش‌نمایش پیامک" })).toHaveTextContent(
      "عبدالرحمن عزیز، فردا تعطیل است. لغو11",
    );
  });
});
