import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import { gymToday, jalaliPartsOf, toPersianDigits } from "@/lib/format";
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

import type { DiscountCode } from "../api";

const yalda: DiscountCode = {
  id: "0199a000-0000-7000-8000-000000001701",
  code: "YALDA",
  kind: "Percent",
  value: 20,
  lastDay: "2027-01-10",
  maxUses: 10,
  memberId: null,
  memberFullName: null,
  state: "Active",
  uses: 3,
  totalDiscount: 648000,
  createdAt: "2026-12-27T08:00:00Z",
};

const rezas: DiscountCode = {
  ...yalda,
  id: "0199a000-0000-7000-8000-000000001702",
  code: "REZA",
  kind: "Amount",
  value: 100000,
  maxUses: null,
  memberId: reza.id,
  memberFullName: reza.fullName,
  state: "Stopped",
  uses: 0,
  totalDiscount: 0,
};

function renderCodes(
  items: DiscountCode[] = [yalda, rezas],
  handlers: Record<string, Handler> = {},
) {
  const api = mockApi({
    ...signedInHandlers(owner),
    "GET /api/discount-codes": () =>
      json(200, { items, page: 1, pageSize: 20, totalCount: items.length }),
    ...handlers,
  });
  renderApp("/discount-codes", { session: session() });
  return api;
}

const nextYear = jalaliPartsOf(gymToday())!.year + 1;

/** Opens «کد جدید» and fills in what every code has; the box is given back. */
async function openForm(code: string) {
  fireEvent.click(await screen.findByRole("button", { name: "کد جدید" }));
  const form = screen.getByLabelText("کد").closest("form")!;
  fireEvent.change(within(form).getByLabelText("کد"), { target: { value: code } });
  chooseDate("آخرین روز", `${nextYear}/01/01`, form);
  return form;
}

describe("DiscountCodesPage", () => {
  it("DiscountCodes_Staff_SeesNoAccessMessageAndNoRequest", async () => {
    const api = mockApi(signedInHandlers(staffUser));

    renderApp("/discount-codes", { session: session() });

    // §3 Discount codes: the desk types a code and never sees the list.
    expect(await screen.findByText("اجازهٔ دسترسی به این بخش را ندارید.")).toBeInTheDocument();
    expect(api.requestsTo("GET", "/api/discount-codes")).toHaveLength(0);
  });

  it("DiscountCodes_Loaded_ShowEachWithWhatBecameOfIt", async () => {
    renderCodes();

    const first = (await screen.findByText("YALDA")).closest("tr")!;
    expect(first).toHaveTextContent("۲۰٪");
    expect(first).toHaveTextContent("۳ از ۱۰");
    expect(first).toHaveTextContent("۶۴۸٬۰۰۰ تومان");
    expect(first).toHaveTextContent("همهٔ اعضا");
    expect(within(first).getByText("فعال")).toBeInTheDocument();
    const second = screen.getByText("REZA").closest("tr")!;
    expect(second).toHaveTextContent("۱۰۰٬۰۰۰ تومان");
    expect(within(second).getByText("متوقف")).toBeInTheDocument();
    expect(within(second).getByRole("link", { name: "رضا احمدی" })).toHaveAttribute(
      "href",
      `/members/${reza.id}`,
    );
  });

  it("DiscountCodes_OnePastItsLastDay_HasNothingToStop", async () => {
    renderCodes([{ ...yalda, state: "Expired" }]);

    const row = (await screen.findByText("YALDA")).closest("tr")!;
    expect(within(row).getByText("مهلت گذشته")).toBeInTheDocument();
    expect(within(row).queryByRole("button")).not.toBeInTheDocument();
  });

  it("DiscountCodes_NewPercentage_IsSentAsTheServerKeepsIt", async () => {
    const api = renderCodes([], { "POST /api/discount-codes": () => json(201, yalda) });

    const form = await openForm(" yalda۵ ");
    fireEvent.change(within(form).getByLabelText("چند درصد؟"), { target: { value: "۲۰" } });
    fireEvent.change(within(form).getByLabelText("چند نفر؟ (اختیاری)"), {
      target: { value: "۱۰" },
    });
    fireEvent.click(within(form).getByRole("button", { name: "ساختن کد" }));

    expect(await screen.findByRole("status")).toHaveTextContent("کد YALDA ساخته شد");
    const [request] = api.requestsTo("POST", "/api/discount-codes");
    expect(await request!.json()).toEqual({
      code: "YALDA5",
      kind: "Percent",
      value: 20,
      lastDay: expect.stringMatching(/^\d{4}-03-2\d$/) as string,
      maxUses: 10,
      memberId: null,
    });
  });

  it("DiscountCodes_NewAmountForOneMember_SendsBoth", async () => {
    const api = renderCodes([], {
      "GET /api/members": () => membersPage([reza]),
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
      "POST /api/discount-codes": () => json(201, rezas),
    });

    const form = await openForm("REZA");
    fireEvent.change(within(form).getByLabelText("نوع تخفیف"), { target: { value: "Amount" } });
    fireEvent.change(within(form).getByLabelText("چقدر؟ (تومان)"), {
      target: { value: "۱۰۰۰۰۰" },
    });
    fireEvent.change(within(form).getByLabelText("فقط برای (اختیاری)"), {
      target: { value: "رضا" },
    });
    fireEvent.click(await within(form).findByRole("button", { name: /رضا احمدی/ }));
    fireEvent.click(within(form).getByRole("button", { name: "ساختن کد" }));

    await screen.findByRole("status");
    const [request] = api.requestsTo("POST", "/api/discount-codes");
    expect(await request!.json()).toMatchObject({
      kind: "Amount",
      value: "100000",
      maxUses: null,
      memberId: reza.id,
    });
  });

  it("DiscountCodes_WhatNoCodeMayBe_IsSaidBeforeSending", async () => {
    const api = renderCodes([]);

    fireEvent.click(await screen.findByRole("button", { name: "کد جدید" }));
    const form = screen.getByLabelText("کد").closest("form")!;
    fireEvent.change(within(form).getByLabelText("کد"), { target: { value: "یلدا" } });
    fireEvent.change(within(form).getByLabelText("چند درصد؟"), { target: { value: "100" } });
    fireEvent.change(within(form).getByLabelText("چند نفر؟ (اختیاری)"), {
      target: { value: "0" },
    });
    fireEvent.click(within(form).getByRole("button", { name: "ساختن کد" }));

    expect(await within(form).findByText(/۳ تا ۲۰ حرف انگلیسی/)).toBeInTheDocument();
    expect(within(form).getByText("درصد باید عددی از ۱ تا ۹۹ باشد.")).toBeInTheDocument();
    expect(within(form).getByText("آخرین روز کد را انتخاب کنید.")).toBeInTheDocument();
    expect(within(form).getByText("تعداد باید از ۱ تا ۱۰۰٬۰۰۰ باشد.")).toBeInTheDocument();
    expect(api.requestsTo("POST", "/api/discount-codes")).toHaveLength(0);
  });

  it("DiscountCodes_LettersAlreadyTaken_SaysSoUnderTheBox", async () => {
    renderCodes([], {
      "POST /api/discount-codes": () => problem(409, "Discounts.CodeAlreadyExists"),
    });

    const form = await openForm("YALDA");
    fireEvent.change(within(form).getByLabelText("چند درصد؟"), { target: { value: "20" } });
    fireEvent.click(within(form).getByRole("button", { name: "ساختن کد" }));

    expect(
      await within(form).findByText("این کد قبلاً ساخته شده است. کد دیگری بنویسید."),
    ).toBeInTheDocument();
    expect(within(form).getByLabelText("کد")).toHaveAttribute("aria-invalid", "true");
  });

  it("DiscountCodes_StopAndStartAgain_AskTheServerAndSaySo", async () => {
    const api = renderCodes(undefined, {
      [`POST /api/discount-codes/${yalda.id}/stop`]: () =>
        json(200, { ...yalda, state: "Stopped" }),
      [`POST /api/discount-codes/${rezas.id}/resume`]: () =>
        json(200, { ...rezas, state: "Active" }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "توقف کد YALDA" }));
    expect(await screen.findByRole("status")).toHaveTextContent("کد YALDA متوقف شد.");
    await waitFor(() =>
      expect(screen.getByRole("button", { name: "فعال کردن کد REZA" })).toBeEnabled(),
    );
    fireEvent.click(screen.getByRole("button", { name: "فعال کردن کد REZA" }));
    await waitFor(() =>
      expect(screen.getByRole("status")).toHaveTextContent("کد REZA دوباره فعال شد."),
    );
    expect(api.requestsTo("POST", `/api/discount-codes/${yalda.id}/stop`)).toHaveLength(1);
  });

  it("DiscountCodes_StartedAgainAfterItsLastDay_SaysItDoesNotWork", async () => {
    renderCodes([rezas], {
      [`POST /api/discount-codes/${rezas.id}/resume`]: () =>
        json(200, { ...rezas, state: "Expired" }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "فعال کردن کد REZA" }));

    expect(await screen.findByRole("status")).toHaveTextContent("مهلتش گذشته است و کار نمی‌کند");
  });

  it("DiscountCodes_UsedUp_CanStillBeStoppedSinceACancelledPlanGivesItsUseBack", async () => {
    renderCodes([{ ...yalda, state: "UsedUp" }]);

    expect(await screen.findByRole("button", { name: "توقف کد YALDA" })).toBeEnabled();
  });

  it("DiscountCodes_None_SaysSo", async () => {
    renderCodes([]);

    expect(await screen.findByText("هنوز کد تخفیفی ساخته نشده است.")).toBeInTheDocument();
    expect(screen.getByText(`(${toPersianDigits(0)})`)).toBeInTheDocument();
  });
});
