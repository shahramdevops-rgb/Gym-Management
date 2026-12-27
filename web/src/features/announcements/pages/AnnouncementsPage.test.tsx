import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import type { DiscountCode } from "@/features/discounts/api";
import { gymToday, jalaliPartsOf } from "@/lib/format";
import { chooseDate } from "@/test/jalaliDate";
import { membersPage, reza } from "@/test/members";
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
import { renderApp } from "@/test/renderApp";

import type { Announcement } from "../api";

const yalda: Announcement = {
  id: "0199a000-0000-7000-8000-000000001901",
  title: "تخفیف یلدا",
  text: "سلام\nتا جمعه منتظرتان هستیم.",
  audience: "PlanEnded",
  endedWithinDays: 90,
  memberId: null,
  memberFullName: null,
  lastDay: "2027-01-10",
  discountCode: "YALDA",
  state: "Shown",
  seenCount: 3,
  createdAt: "2026-12-27T08:00:00Z",
};

const rezas: Announcement = {
  ...yalda,
  id: "0199a000-0000-7000-8000-000000001902",
  title: "برای رضا",
  audience: "OneMember",
  endedWithinDays: null,
  memberId: reza.id,
  memberFullName: reza.fullName,
  discountCode: null,
  state: "TakenBack",
  seenCount: 0,
};

const nextYear = jalaliPartsOf(gymToday())!.year + 1;

const openCode: DiscountCode = {
  id: "0199a000-0000-7000-8000-000000001701",
  code: "YALDA",
  kind: "Percent",
  value: 20,
  // In any year this runs, after today and before the days the tests choose.
  lastDay: new Date(Date.parse(gymToday()) + 86_400_000).toISOString().slice(0, 10),
  maxUses: null,
  memberId: null,
  memberFullName: null,
  state: "Active",
  uses: 0,
  totalDiscount: 0,
  createdAt: "2026-12-27T08:00:00Z",
};

const rezasCode: DiscountCode = {
  ...openCode,
  id: "0199a000-0000-7000-8000-000000001702",
  code: "REZA",
  memberId: reza.id,
  memberFullName: reza.fullName,
};

const stoppedCode: DiscountCode = {
  ...openCode,
  id: "0199a000-0000-7000-8000-000000001703",
  code: "OLD",
  state: "Stopped",
};

const page = (items: unknown[]) =>
  json(200, { items, page: 1, pageSize: 20, totalCount: items.length });

function renderAnnouncements(
  items: Announcement[] = [yalda, rezas],
  handlers: Record<string, Handler> = {},
) {
  const api = mockApi({
    ...signedInHandlers(owner),
    "GET /api/announcements": () => page(items),
    "GET /api/discount-codes": () => page([openCode, rezasCode, stoppedCode]),
    "GET /api/members": () => membersPage([reza]),
    [`GET /api/members/${reza.id}`]: () => json(200, reza),
    ...handlers,
  });
  renderApp("/announcements", { session: session() });
  return api;
}

/** Opens «اعلان جدید» with its title and text written; the form is given back. */
async function openForm() {
  fireEvent.click(await screen.findByRole("button", { name: "اعلان جدید" }));
  const form = screen.getByLabelText("عنوان").closest("form")!;
  fireEvent.change(within(form).getByLabelText("عنوان"), { target: { value: " تخفیف یلدا " } });
  fireEvent.change(within(form).getByLabelText("متن"), { target: { value: "تا جمعه" } });
  return form;
}

const send = (form: HTMLElement) =>
  fireEvent.click(within(form).getByRole("button", { name: "گذاشتن اعلان" }));

describe("AnnouncementsPage", () => {
  it("Announcements_Staff_SeesNoAccessMessageAndNoRequest", async () => {
    const api = mockApi(signedInHandlers(staffUser));

    renderApp("/announcements", { session: session() });

    expect(await screen.findByText("اجازهٔ دسترسی به این بخش را ندارید.")).toBeInTheDocument();
    expect(api.requestsTo("GET", "/api/announcements")).toHaveLength(0);
  });

  it("Announcements_Loaded_ShowEachWithWhoItIsForAndWhoSawIt", async () => {
    renderAnnouncements();

    const [first, second] = within(
      await screen.findByRole("list", { name: "فهرست اعلان‌ها" }),
    ).getAllByRole("listitem");
    expect(first).toHaveTextContent("پلن تمام‌شده‌های ۹۰ روز اخیر");
    expect(first).toHaveTextContent("YALDA");
    expect(first).toHaveTextContent("۳ نفر دیده‌اند");
    expect(within(first!).getByText("در حال نمایش")).toBeInTheDocument();
    expect(within(second!).getByRole("link", { name: reza.fullName })).toHaveAttribute(
      "href",
      `/members/${reza.id}`,
    );
    expect(second).toHaveTextContent("هنوز کسی ندیده است");
    // Taken back already.
    expect(within(second!).queryByRole("button")).not.toBeInTheDocument();
  });

  it("Announcements_NewForThosePlanEnded_SendsTheDaysTyped", async () => {
    const api = renderAnnouncements([], { "POST /api/announcements": () => json(201, yalda) });

    const form = await openForm();
    fireEvent.change(within(form).getByLabelText("برای چه کسانی؟"), {
      target: { value: "PlanEnded" },
    });
    expect(within(form).getByLabelText("در چند روز اخیر؟")).toHaveValue("۹۰");
    fireEvent.change(within(form).getByLabelText("در چند روز اخیر؟"), { target: { value: "۶۰" } });
    chooseDate("آخرین روز نمایش", `${nextYear}/01/01`, form);
    send(form);

    expect(await screen.findByRole("status")).toHaveTextContent("اعلان «تخفیف یلدا» گذاشته شد");
    const [request] = api.requestsTo("POST", "/api/announcements");
    expect(await request!.json()).toEqual({
      title: "تخفیف یلدا",
      text: "تا جمعه",
      audience: "PlanEnded",
      endedWithinDays: 60,
      memberId: null,
      lastDay: expect.stringMatching(/^\d{4}-03-2\d$/) as string,
      discountCodeId: null,
    });
  });

  it("Announcements_ACodeChosen_BringsItsLastDayAndAStoppedOneIsNotOffered", async () => {
    const api = renderAnnouncements([], { "POST /api/announcements": () => json(201, yalda) });

    const form = await openForm();
    await within(form).findByRole("option", { name: /^YALDA با ۲۰٪، تا / });
    expect(within(form).queryByRole("option", { name: /OLD/ })).not.toBeInTheDocument();
    chooseDate("آخرین روز نمایش", `${nextYear}/01/01`, form);
    fireEvent.change(within(form).getByLabelText("کد تخفیف (اختیاری)"), {
      target: { value: openCode.id },
    });
    send(form);

    await screen.findByRole("status");
    const [request] = api.requestsTo("POST", "/api/announcements");
    expect(await request!.json()).toMatchObject({
      audience: "ActiveMembers",
      endedWithinDays: null,
      lastDay: openCode.lastDay,
      discountCodeId: openCode.id,
    });
  });

  it("Announcements_OneMembersCodeChosen_IsForThatMember", async () => {
    const api = renderAnnouncements([], { "POST /api/announcements": () => json(201, rezas) });

    const form = await openForm();
    await within(form).findByRole("option", { name: /REZA/ });
    fireEvent.change(within(form).getByLabelText("کد تخفیف (اختیاری)"), {
      target: { value: rezasCode.id },
    });
    expect(await within(form).findByText(reza.fullName)).toBeInTheDocument();
    send(form);

    await screen.findByRole("status");
    const [request] = api.requestsTo("POST", "/api/announcements");
    expect(await request!.json()).toMatchObject({
      audience: "OneMember",
      memberId: reza.id,
      discountCodeId: rezasCode.id,
    });
  });

  it("Announcements_WhatNoneMayBe_IsSaidBeforeSending", async () => {
    const api = renderAnnouncements([]);

    fireEvent.click(await screen.findByRole("button", { name: "اعلان جدید" }));
    const form = screen.getByLabelText("عنوان").closest("form")!;
    fireEvent.change(within(form).getByLabelText("برای چه کسانی؟"), {
      target: { value: "OneMember" },
    });
    send(form);

    expect(await within(form).findByText("عنوان اعلان را بنویسید.")).toBeInTheDocument();
    expect(within(form).getByText("متن اعلان را بنویسید.")).toBeInTheDocument();
    expect(within(form).getByText("عضوی را که اعلان برای اوست انتخاب کنید.")).toBeInTheDocument();
    expect(within(form).getByText("آخرین روز نمایش اعلان را انتخاب کنید.")).toBeInTheDocument();
    expect(api.requestsTo("POST", "/api/announcements")).toHaveLength(0);
  });

  it("Announcements_ACodeStoppedMeanwhile_SaysSoUnderTheBox", async () => {
    renderAnnouncements([], {
      "POST /api/announcements": () => problem(422, "Discounts.Stopped"),
    });

    const form = await openForm();
    await within(form).findByRole("option", { name: /YALDA/ });
    fireEvent.change(within(form).getByLabelText("کد تخفیف (اختیاری)"), {
      target: { value: openCode.id },
    });
    send(form);

    expect(await within(form).findByText("این کد تخفیف دیگر فعال نیست.")).toBeInTheDocument();
  });

  it("Announcements_TakeBack_AsksFirst", async () => {
    const api = renderAnnouncements(undefined, {
      [`POST /api/announcements/${yalda.id}/take-back`]: () =>
        json(200, { ...yalda, state: "TakenBack" }),
    });
    const path = `/api/announcements/${yalda.id}/take-back`;

    fireEvent.click(await screen.findByRole("button", { name: "برداشتن اعلان تخفیف یلدا" }));
    fireEvent.click(await screen.findByRole("button", { name: "خیر، برگرد" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(api.requestsTo("POST", path)).toHaveLength(0);

    fireEvent.click(screen.getByRole("button", { name: "برداشتن اعلان تخفیف یلدا" }));
    fireEvent.click(await screen.findByRole("button", { name: "بله، برداشته شود" }));
    expect(await screen.findByRole("status")).toHaveTextContent("اعلان «تخفیف یلدا» برداشته شد.");
    expect(api.requestsTo("POST", path)).toHaveLength(1);
  });

  it("Announcements_None_SaysSo", async () => {
    renderAnnouncements([]);

    expect(await screen.findByText("هنوز اعلانی گذاشته نشده است.")).toBeInTheDocument();
  });
});
