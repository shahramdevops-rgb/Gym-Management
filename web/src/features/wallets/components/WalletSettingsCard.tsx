import { useState, type ChangeEvent, type ReactNode } from "react";
import { Controller, useForm, useWatch } from "react-hook-form";

import { MoneyField } from "@/components/FormField";
import { NewBadge } from "@/components/NewBadge";
import { OnSwitch } from "@/components/OnSwitch";
import { SaveRow, StaleAlert, type SaveNotice } from "@/components/SaveRow";
import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { applyServerErrors, useUnchanged, zodResolver } from "@/lib/forms";
import { formatMoney } from "@/lib/format";
import { moneyOrNull } from "@/lib/money";

import {
  useUpdateWalletSettings,
  useWalletSettings,
  walletNewUntil,
  type WalletSettings,
  type WalletSettingsInput,
} from "../api";
import { walletSettingsSchema, type WalletSettingsValues } from "../schemas";

const changedConcurrently = "Wallet.SettingsChangedConcurrently";
const titleId = "wallet-settings-title";

const codeFields = {
  "Wallet.MinChargeAboveMax": "minCharge",
  "Wallet.MaxChargeAboveMaxBalance": "maxCharge",
  "Wallet.MaxBalanceBelowLargestPlan": "maxBalance",
} as const;

function isCode(problem: unknown, code: string): boolean {
  return (
    typeof problem === "object" && problem !== null && "code" in problem && problem.code === code
  );
}

/** The form's text for an amount as the API sent it; empty while the Owner has not set it. */
function amountText(amount: number | string | null): string {
  return amount === null ? "" : String(amount).replace(/\.00$/, "");
}

/** The request these values make: what a save sends, and what "nothing changed" compares. */
function toInput(
  values: WalletSettingsValues,
  version: WalletSettings["version"],
): WalletSettingsInput {
  return {
    isEnabled: values.isEnabled,
    isOnlineEnabled: values.isEnabled && values.isOnlineEnabled,
    minCharge: moneyOrNull(values.minCharge),
    maxCharge: moneyOrNull(values.maxCharge),
    maxBalance: moneyOrNull(values.maxBalance),
    version,
  };
}

/**
 * Owner only, on the settings screen (roadmap 18.4): the members' wallets (BUSINESS_RULES.md §18
 * *The limits*), two switches and three limits, saved together. Until it is switched on, only this card
 * and the one of its SMS speak of a wallet anywhere in the panel.
 *
 * Filled from one `version` and sent back with it, like the prices: if someone saved meanwhile,
 * the card says so and offers to load their settings.
 */
export function WalletSettingsCard() {
  const settings = useWalletSettings();
  const [stale, setStale] = useState(false);
  const [reloading, setReloading] = useState(false);
  // Held here, not in the form: a save changes the version, which rebuilds the form below.
  const [notice, setNotice] = useState<SaveNotice>(null);

  async function reload() {
    setReloading(true);
    await settings.refetch();
    setReloading(false);
    setStale(false);
  }

  return (
    <Card role="region" aria-labelledby={titleId}>
      <CardHeader>
        <CardTitle id={titleId} className="flex items-center gap-2">
          کیف پول
          <NewBadge until={walletNewUntil} />
        </CardTitle>
        <CardDescription>
          با روشن کردن آن، پذیرش می‌تواند از عضو پول پیش بگیرد و در کیف پولش بگذارد؛ عضو بعد با همان
          پول پلن، تک‌جلسه، هوازی و بوفه را پرداخت می‌کند. خاموش کردن فقط شارژ تازه را می‌بندد:
          موجودی‌ها سر جایشان می‌مانند و خرج می‌شوند.
        </CardDescription>
      </CardHeader>
      <CardContent>
        {settings.isPending ? (
          <LoadingState />
        ) : settings.isError ? (
          <Alert variant="destructive">{errorMessage(settings.error)}</Alert>
        ) : (
          // Keyed by version, so fresh settings rebuild the form with their values.
          <WalletSettingsForm
            key={String(settings.data.version)}
            current={settings.data}
            notice={notice}
            onNotice={setNotice}
            onStale={() => setStale(true)}
            stale={
              stale ? (
                <StaleAlert
                  code={changedConcurrently}
                  reloading={reloading}
                  onReload={() => void reload()}
                />
              ) : undefined
            }
          />
        )}
      </CardContent>
    </Card>
  );
}

interface WalletSettingsFormProps {
  current: WalletSettings;
  notice: SaveNotice;
  onNotice: (notice: SaveNotice) => void;
  onStale: () => void;
  stale: ReactNode;
}

const limits = [
  { name: "minCharge", label: "کمترین شارژ (تومان)" },
  { name: "maxCharge", label: "بیشترین شارژ در هر بار (تومان)" },
  { name: "maxBalance", label: "سقف موجودی (تومان)" },
] as const;

/**
 * «ذخیره» is always enabled; pressed with everything as it was, it sends nothing and says so beside
 * the button, like every edit form (roadmap 13.2c). Any change clears the line.
 */
function WalletSettingsForm({
  current,
  notice,
  onNotice,
  onStale,
  stale,
}: WalletSettingsFormProps) {
  const updateSettings = useUpdateWalletSettings();
  const defaultValues: WalletSettingsValues = {
    isEnabled: current.isEnabled,
    isOnlineEnabled: current.isOnlineEnabled,
    minCharge: amountText(current.minCharge),
    maxCharge: amountText(current.maxCharge),
    maxBalance: amountText(current.maxBalance),
  };
  const isUnchanged = useUnchanged(() => toInput(defaultValues, current.version));
  const form = useForm<WalletSettingsValues>({
    resolver: zodResolver(walletSettingsSchema),
    defaultValues,
  });

  const submit = form.handleSubmit(async (values) => {
    const input = toInput(values, current.version);
    if (isUnchanged(input)) {
      onNotice("unchanged");
      return;
    }

    onNotice(null);
    try {
      await updateSettings.mutateAsync(input);
      onNotice("saved");
    } catch (problem) {
      if (isCode(problem, changedConcurrently)) {
        onStale();
        return;
      }
      applyServerErrors(problem, form.setError, codeFields);
    }
  });

  const { errors, isSubmitting } = form.formState;
  const isOn = useWatch({ control: form.control, name: "isEnabled" });
  // The second switch goes off with the first, and is not on again by itself (§18).
  const walletSwitch = form.register("isEnabled", {
    onChange: (event: ChangeEvent<HTMLInputElement>) => {
      if (!event.target.checked) {
        form.setValue("isOnlineEnabled", false);
      }
    },
  });

  return (
    // Every box is a native input, and their change events bubble up to here.
    <form className="grid gap-4" onSubmit={submit} onChange={() => onNotice(null)} noValidate>
      <div className="space-y-2">
        <div className="flex flex-wrap gap-2">
          <OnSwitch label="شارژ کیف پول روشن باشد" {...walletSwitch} />
          <OnSwitch
            label="عضو خودش هم آنلاین شارژ کند"
            {...form.register("isOnlineEnabled")}
            disabled={!isOn}
          />
        </div>
        <p className="text-xs text-muted-foreground">
          شارژ آنلاین در اپ باشگاه و از درگاه بانکی است، با همین سه مبلغ. موجودی کیف پولی که آنلاین
          شارژ شده باشد فقط با انتقال بانکی پس داده می‌شود.
          {!current.isGatewayOpen && " درگاه بانکی هنوز باز نشده، پس تا آن روز در اپ دیده نمی‌شود."}
        </p>
      </div>

      <div className="flex flex-wrap items-start gap-3">
        {limits.map((limit) => (
          <div key={limit.name} className="w-56 max-lg:w-full">
            <Controller
              control={form.control}
              name={limit.name}
              render={({ field }) => (
                <MoneyField
                  label={limit.label}
                  error={errors[limit.name]?.message}
                  name={field.name}
                  value={field.value}
                  onChange={field.onChange}
                  onBlur={field.onBlur}
                />
              )}
            />
          </div>
        ))}
      </div>
      {current.largestPlanPrice !== null && (
        <p className="text-xs text-muted-foreground">
          سقف موجودی از قیمت بزرگ‌ترین پلن (امروز {formatMoney(current.largestPlanPrice)}) کمتر
          نمی‌شود، تا آن پلن را هم بشود با کیف پول خرید. اگر قیمت‌ها بالا بروند، سقف هم خودش تا همان
          قیمت بالا می‌رود.
        </p>
      )}

      <SaveRow error={errors.root?.server?.message} notice={notice} stale={stale}>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting ? "در حال ذخیره…" : "ذخیره"}
        </Button>
      </SaveRow>
    </form>
  );
}
