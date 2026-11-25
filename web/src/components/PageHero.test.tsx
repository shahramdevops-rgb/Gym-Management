import { render, screen } from "@testing-library/react";
import { LockKeyhole } from "lucide-react";

import { PageHero } from "./PageHero";

describe("PageHero", () => {
  it("PageHero_TitleOnPhoneOnly_HiddenOnTheComputerButStillTheHeading", () => {
    // The locker map's banner (asked by the developer, 1405/09/06): on the computer the legend takes
    // the title's room; a screen reader, and every test that looks for the page, still find it.
    render(
      <PageHero title="ورود با کمد" icon={LockKeyhole} titleOnPhoneOnly>
        <p>راهنما</p>
      </PageHero>,
    );

    const heading = screen.getByRole("heading", { level: 2, name: "ورود با کمد" });
    expect(heading).toHaveClass("lg:sr-only");
    expect(heading.parentElement).toHaveClass("lg:contents");
    expect(heading.previousElementSibling).toHaveClass("lg:hidden");
  });

  it("PageHero_ByDefault_ShowsTheTitleEverywhere", () => {
    render(<PageHero title="داخل باشگاه" icon={LockKeyhole} />);

    const heading = screen.getByRole("heading", { level: 2, name: "داخل باشگاه" });
    expect(heading).not.toHaveClass("lg:sr-only");
    expect(heading.previousElementSibling).not.toHaveClass("lg:hidden");
  });
});
