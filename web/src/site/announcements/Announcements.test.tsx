import { fireEvent, screen, waitFor } from "@testing-library/react";

import { json, mockApi, problem, type Handler } from "@/test/mockApi";

import {
  activeMember,
  emptyHome,
  planOffer,
  renderSite,
  siteAccess,
  trainer,
} from "../test/renderSite";
import type { MyAnnouncement } from "./api";

const news: MyAnnouncement = {
  id: "0199a000-0000-7000-8000-000000001911",
  title: "تعطیلی باشگاه",
  text: "جمعه باشگاه بسته است.",
  on: "2026-12-27",
  isNew: true,
  discountCode: null,
};

const withCode: MyAnnouncement = {
  ...news,
  id: "0199a000-0000-7000-8000-000000001912",
  title: "تخفیف یلدا",
  isNew: false,
  discountCode: { code: "YALDA", kind: "Percent", value: 20, lastDay: "2027-01-10", refusal: null },
};

const seen = "/api/site/me/announcements/seen";

function renderAt(
  url: string,
  items: MyAnnouncement[],
  handlers: Record<string, Handler> = {},
  access = siteAccess(),
) {
  const api = mockApi({
    ...emptyHome,
    "GET /api/site/me": () => json(200, access.me),
    "GET /api/site/me/announcements": () => json(200, { items }),
    [`POST ${seen}`]: () => json(200, { items: items.map((item) => ({ ...item, isNew: false })) }),
    ...handlers,
  });
  return { api, ...renderSite(url, { access }) };
}

const buyingIsOpen = {
  "GET /api/site/me/purchases/offer": () => json(200, planOffer()),
};

/** jsdom has no clipboard, as a page on an insecure address has none. */
function withClipboard(writeText: (text: string) => Promise<void>) {
  Object.defineProperty(navigator, "clipboard", { value: { writeText }, configurable: true });
}

afterEach(() => {
  Reflect.deleteProperty(navigator, "clipboard");
});

const seenButton = (item: MyAnnouncement) => ({ name: `دیدم: ${item.title}` });

describe("new announcements on the member's home", () => {
  it("Home_ANewOne_IsThereWholeAndTheSeenOneIsNot", async () => {
    renderAt("/", [news, withCode]);

    expect(await screen.findByRole("heading", { name: news.title })).toBeInTheDocument();
    expect(screen.getByText(news.text)).toBeInTheDocument();
    expect(screen.getByText("۱۴۰۵/۱۰/۰۶")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: withCode.title })).not.toBeInTheDocument();
    // It is on the screen itself, so the bell does not count it.
    expect(screen.getByRole("link", { name: "اعلان‌ها" })).toHaveAttribute(
      "href",
      "/announcements",
    );
  });

  it("Home_Seen_LeavesTheHomeAndStaysOnThePage", async () => {
    const { api } = renderAt("/", [news]);

    fireEvent.click(await screen.findByRole("button", seenButton(news)));

    await waitFor(() =>
      expect(screen.queryByRole("heading", { name: news.title })).not.toBeInTheDocument(),
    );
    expect(await api.requestsTo("POST", seen)[0]!.json()).toEqual({ ids: [news.id] });
  });

  it("Home_SeenButTheGymDidNotAnswer_StaysAndSaysSo", async () => {
    renderAt("/", [news], { [`POST ${seen}`]: () => problem(500, "Unexpected") });

    fireEvent.click(await screen.findByRole("button", seenButton(news)));

    expect(await screen.findByRole("alert")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: news.title })).toBeInTheDocument();
    expect(screen.getByRole("button", seenButton(news))).toBeEnabled();
  });

  it("Home_MoreThanThreeNew_ShowsThreeAndTheBellCountsTheRest", async () => {
    const five = [1, 2, 3, 4, 5].map((number) => ({
      ...news,
      id: news.id.slice(0, -1) + number,
      title: `اعلان ${number}`,
    }));
    renderAt("/", five, {
      [`POST ${seen}`]: () =>
        json(200, { items: [{ ...five[0]!, isNew: false }, ...five.slice(1)] }),
    });

    await screen.findByRole("heading", { name: "اعلان 3" });
    expect(screen.queryByRole("heading", { name: "اعلان 4" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "۲ اعلان تازهٔ دیگر" })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", seenButton(five[0]!)));
    expect(await screen.findByRole("heading", { name: "اعلان 4" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "۱ اعلان تازهٔ دیگر" })).toBeInTheDocument();
  });

  it("Home_NotReadable_StaysQuiet", async () => {
    const { api } = renderAt("/", [], {
      "GET /api/site/me/announcements": () => problem(500, "Unexpected"),
    });

    // It is quiet while it asks too, so the second try is waited for.
    await waitFor(
      () => expect(api.requestsTo("GET", "/api/site/me/announcements")).toHaveLength(2),
      { timeout: 4000 },
    );
    expect(screen.getByRole("link", { name: "اعلان‌ها" })).toBeInTheDocument();
  });

  it("Home_ATrainerWhoIsAMember_FindsItOnTheMembersPage", async () => {
    const both = siteAccess({ trainer });
    renderAt("/membership", [news], {}, both);

    expect(await screen.findByRole("heading", { name: news.title })).toBeInTheDocument();
  });

  it("Home_ADeactivatedMember_HasNone", async () => {
    const gone = siteAccess({ member: { ...activeMember, isActive: false } });
    const { api } = renderAt("/", [news], {}, gone);

    await screen.findByText(/عضویت شما در باشگاه غیرفعال است/);
    expect(screen.queryByRole("link", { name: /اعلان/ })).not.toBeInTheDocument();
    expect(api.requestsTo("GET", "/api/site/me/announcements")).toHaveLength(0);
  });
});

describe("«اعلان‌ها» in the app", () => {
  it("Page_Opened_HasEveryOneAndSendsNothingByItself", async () => {
    const { api } = renderAt("/announcements", [news, withCode]);

    expect(await screen.findByRole("heading", { name: news.title })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: withCode.title })).toBeInTheDocument();
    expect(screen.queryByRole("button", seenButton(withCode))).not.toBeInTheDocument();
    expect(api.requestsTo("POST", seen)).toHaveLength(0);

    fireEvent.click(screen.getByRole("button", seenButton(news)));
    await waitFor(() =>
      expect(screen.queryByRole("button", seenButton(news))).not.toBeInTheDocument(),
    );
    expect(screen.getByRole("heading", { name: news.title })).toBeInTheDocument();
  });

  it("Page_None_SaysSoAndSendsNothing", async () => {
    const { api } = renderAt("/announcements", []);

    expect(await screen.findByText("فعلاً اعلانی ندارید.")).toBeInTheDocument();
    expect(api.requestsTo("POST", seen)).toHaveLength(0);
  });

  it("Page_ATrainerWhoIsNoMember_GoesHome", async () => {
    const onlyTrainer = siteAccess({ member: null, trainer });
    const { router } = renderAt("/announcements", [], {}, onlyTrainer);

    await waitFor(() => expect(router.state.location.pathname).toBe("/"));
  });

  it("Code_BuyingOpen_IsCopiedAndLeadsToThePlanWithItTyped", async () => {
    const copied: string[] = [];
    withClipboard((text) => {
      copied.push(text);
      return Promise.resolve();
    });
    renderAt("/announcements", [withCode], {
      ...buyingIsOpen,
      "GET /api/site/me/purchases/discounted-price": () =>
        json(200, { code: "YALDA", fullPrice: 1_080_000, discountAmount: 216_000, price: 864_000 }),
    });

    expect(await screen.findByText("YALDA")).toBeInTheDocument();
    expect(screen.getByText("کد ۲۰٪ تخفیف، تا ۱۴۰۵/۱۰/۲۰")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "کپی" }));
    expect(await screen.findByText("کپی شد")).toBeInTheDocument();
    expect(copied).toEqual(["YALDA"]);

    fireEvent.click(await screen.findByRole("link", { name: "خرید با این کد" }));
    expect(await screen.findByText(/۲۱۶٬۰۰۰ تومان تخفیف/)).toBeInTheDocument();
  });

  it("Code_NoClipboard_SaysItWasNotCopied", async () => {
    renderAt("/announcements", [withCode], buyingIsOpen);

    fireEvent.click(await screen.findByRole("button", { name: "کپی" }));

    expect(await screen.findByText("کپی نشد")).toBeInTheDocument();
  });

  it("Code_BuyingClosed_IsForTheDesk", async () => {
    renderAt("/announcements", [withCode]);

    expect(await screen.findByText(/آن را به پذیرش باشگاه بگویید/)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "خرید با این کد" })).not.toBeInTheDocument();
  });

  it("Code_ThatDoesNotWorkForThem_SaysWhyInItsPlace", async () => {
    renderAt(
      "/announcements",
      [
        {
          ...withCode,
          discountCode: { ...withCode.discountCode!, refusal: "Discounts.AlreadyUsed" },
        },
      ],
      buyingIsOpen,
    );

    expect(await screen.findByText(/از این کد تخفیف قبلاً استفاده شده است/)).toBeInTheDocument();
    expect(screen.queryByText("YALDA")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "خرید با این کد" })).not.toBeInTheDocument();
  });
});
