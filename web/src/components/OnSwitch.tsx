import type { ComponentProps } from "react";

import { cn } from "@/lib/utils";

interface OnSwitchProps extends Omit<ComponentProps<"input">, "type"> {
  /** The checkbox's name; «روشن» unless the caller says otherwise. */
  label?: string;
}

/**
 * An on/off: a checkbox in a pill that fills in when it is on. First on «تنظیمات پیامک», one per
 * kind of message; also beside each day of «آخرین ورود» in the settings (6.5.40).
 */
export function OnSwitch({ label = "روشن", className, ...input }: OnSwitchProps) {
  return (
    <label
      className={cn(
        "flex w-fit shrink-0 cursor-pointer items-center gap-2 rounded-full border px-3 py-1.5 text-sm",
        "has-checked:border-primary has-checked:bg-primary/10 has-checked:font-medium",
        "has-disabled:cursor-not-allowed has-disabled:opacity-60",
        className,
      )}
    >
      <input type="checkbox" className="size-4 accent-primary" {...input} />
      {label}
    </label>
  );
}
