import { fireEvent, screen, within } from "@testing-library/react";

import type { WalletSettings } from "@/features/wallets/api";
import {
  json,
  mockApi,
  owner,
  problem,
  session,
  signedInHandlers,
  walletSettingsOff,
  type Handler,
} from "@/test/mockApi";
import { pricesResponse } from "@/test/prices";
import { renderApp } from "@/test/renderApp";
import { nothingChanged } from "@/test/saveRow";
import { walletOn } from "@/test/wallets";

// BUSINESS_RULES.md §18 *The limits* and *Switching it on* (roadmap 18.4): the card on «تنظیمات».

function renderSettings(settings: WalletSettings, extra: Record<string, Handler> = {}) {
  const api = mockApi({
    ...signedInHandlers(owner),
    "GET /api/pricing": () => pricesResponse(),
    "GET /api/wallet-settings": () => json(200, settings),
    ...extra,
  });
  renderApp("/settings", { session: session() });

  return api;
}

async function card() {
  const region = await screen.findByRole("region", { name: /کیف پول/ });
  await within(region).findByRole("checkbox", walletSwitch);
  return region;
}

const walletSwitch = { name: "شارژ کیف پول روشن باشد" };
const onlineSwitch = { name: "عضو خودش هم آنلاین شارژ کند" };

function type(region: HTMLElement, label: string, value: string) {
  fireEvent.change(within(region).getByLabelText(label), { target: { value } });
}

const save = (region: HTMLElement) =>
  fireEvent.click(within(region).getByRole("button", { name: "ذخیره" }));

describe("WalletSettingsCard", () => {
  it("WalletSettings_AtFirst_IsOffWithEmptyLimits", async () => {
    renderSettings(walletSettingsOff);

    const region = await card();

    expect(within(region).getByRole("checkbox", walletSwitch)).not.toBeChecked();
    expect(within(region).getByRole("checkbox", onlineSwitch)).not.toBeChecked();
    expect(within(region).getByRole("checkbox", onlineSwitch)).toBeDisabled();
    expect(within(region).getByLabelText("کمترین شارژ (تومان)")).toHaveValue("");
    expect(within(region).getByLabelText("بیشترین شارژ در هر بار (تومان)")).toHaveValue("");
    expect(within(region).getByLabelText("سقف موجودی (تومان)")).toHaveValue("");
    expect(within(region).getByText(/امروز ۴٬۵۰۰٬۰۰۰ تومان/)).toBeInTheDocument();
  });

  it("WalletSettings_SwitchedOnWithALimitEmpty_NamesTheEmptyBoxAndSendsNothing", async () => {
    const api = renderSettings(walletSettingsOff);
    const region = await card();

    fireEvent.click(within(region).getByRole("checkbox", walletSwitch));
    type(region, "کمترین شارژ (تومان)", "100000");
    type(region, "بیشترین شارژ در هر بار (تومان)", "3000000");
    save(region);

    expect(
      await within(region).findAllByText("برای روشن کردن، این مبلغ را وارد کنید."),
    ).toHaveLength(1);
    expect(api.requestsTo("PUT", "/api/wallet-settings")).toHaveLength(0);
  });

  it("WalletSettings_LimitsPastEachOther_IsRefusedOnTheBox", async () => {
    renderSettings(walletOn);
    const region = await card();

    type(region, "کمترین شارژ (تومان)", "4000000");
    save(region);

    expect(
      await within(region).findByText("کمترین مبلغ شارژ نمی‌تواند از بیشترین آن بیشتر باشد."),
    ).toBeInTheDocument();
  });

  it("WalletSettings_Saved_SendsAllThreeWithTheVersionAndSaysSo", async () => {
    const api = renderSettings(walletSettingsOff, {
      "PUT /api/wallet-settings": () => json(200, { ...walletOn, version: 2 }),
    });
    const region = await card();

    fireEvent.click(within(region).getByRole("checkbox", walletSwitch));
    type(region, "کمترین شارژ (تومان)", "۱۰۰٬۰۰۰");
    type(region, "بیشترین شارژ در هر بار (تومان)", "3000000");
    type(region, "سقف موجودی (تومان)", "5000000");
    save(region);

    expect(await within(region).findByText("تغییرها ثبت شد.")).toBeInTheDocument();
    const [request] = api.requestsTo("PUT", "/api/wallet-settings");
    expect(await request!.clone().json()).toEqual({
      isEnabled: true,
      isOnlineEnabled: false,
      minCharge: "100000",
      maxCharge: "3000000",
      maxBalance: "5000000",
      version: 1,
    });
  });

  it.each([
    [false, true],
    [true, false],
  ])(
    "WalletSettings_ChargingOnline_IsSentAndSaysTheGatewayIsClosed: open %s",
    async (isGatewayOpen, saysClosed) => {
      const api = renderSettings(
        { ...walletOn, isGatewayOpen },
        {
          "PUT /api/wallet-settings": () =>
            json(200, { ...walletOn, isOnlineEnabled: true, version: 5 }),
        },
      );
      const region = await card();
      expect(within(region).queryByText(/درگاه بانکی هنوز باز نشده/) !== null).toBe(saysClosed);

      fireEvent.click(within(region).getByRole("checkbox", onlineSwitch));
      save(region);

      expect(await within(region).findByText("تغییرها ثبت شد.")).toBeInTheDocument();
      const [request] = api.requestsTo("PUT", "/api/wallet-settings");
      expect(await request!.clone().json()).toMatchObject({
        isEnabled: true,
        isOnlineEnabled: true,
      });
    },
  );

  it("WalletSettings_WalletSwitchedOff_TakesChargingOnlineWithIt", async () => {
    const api = renderSettings(
      { ...walletOn, isOnlineEnabled: true },
      {
        "PUT /api/wallet-settings": () => json(200, { ...walletOn, isEnabled: false, version: 5 }),
      },
    );
    const region = await card();

    fireEvent.click(within(region).getByRole("checkbox", walletSwitch));
    expect(within(region).getByRole("checkbox", onlineSwitch)).not.toBeChecked();
    save(region);

    expect(await within(region).findByText("تغییرها ثبت شد.")).toBeInTheDocument();
    const [request] = api.requestsTo("PUT", "/api/wallet-settings");
    expect(await request!.clone().json()).toMatchObject({
      isEnabled: false,
      isOnlineEnabled: false,
    });
  });

  it("WalletSettings_NothingChanged_SendsNothingAndSaysSo", async () => {
    const api = renderSettings(walletOn);
    const region = await card();

    save(region);

    expect(await within(region).findByText(nothingChanged)).toBeInTheDocument();
    expect(api.requestsTo("PUT", "/api/wallet-settings")).toHaveLength(0);
  });

  it("WalletSettings_BelowTheLargestPlan_ShowsTheReasonOnTheBox", async () => {
    renderSettings(walletOn, {
      "PUT /api/wallet-settings": () => problem(422, "Wallet.MaxBalanceBelowLargestPlan"),
    });
    const region = await card();

    type(region, "سقف موجودی (تومان)", "4000000");
    save(region);

    expect(
      await within(region).findByText(/سقف موجودی نمی‌تواند از قیمت بزرگ‌ترین پلن/),
    ).toBeInTheDocument();
  });

  it("WalletSettings_SomeoneSavedMeanwhile_OffersToReload", async () => {
    renderSettings(walletOn, {
      "PUT /api/wallet-settings": () => problem(409, "Wallet.SettingsChangedConcurrently"),
    });
    const region = await card();

    fireEvent.click(within(region).getByRole("checkbox", walletSwitch));
    save(region);

    expect(
      await within(region).findByRole("button", { name: "بارگذاری اطلاعات تازه" }),
    ).toBeInTheDocument();
  });
});
