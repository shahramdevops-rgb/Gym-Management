import { cn } from "@/lib/utils";

/**
 * The look of a native `<select>` here, shared by `SelectField`, the date fields' boxes and the
 * last entry's hour and minute boxes (6.5.40).
 *
 * Its own file, not `FormField.tsx`: a file of components that also exports a constant loses
 * React's fast refresh.
 */
export const selectClassName = cn(
  // `select-box`: the open list in the panel's look where the browser allows it (index.css).
  "select-box h-9 w-full min-w-0 rounded-lg border border-input bg-card px-3 py-1 text-base shadow-xs transition-[color,box-shadow] outline-none disabled:pointer-events-none disabled:cursor-not-allowed disabled:opacity-50 max-lg:h-11 md:text-sm",
  "focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/30",
  "aria-invalid:border-destructive aria-invalid:ring-destructive/20",
  // The browser draws the open list on its own white, whatever the box's colour; the
  // options inherit the theme's text colour, which is light in the dark theme and was
  // unreadable. Giving the options the card colours keeps the list readable in both.
  "[&_option]:bg-card [&_option]:text-card-foreground",
);
