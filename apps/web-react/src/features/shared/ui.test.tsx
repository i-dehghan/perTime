import { describe, it, expect, vi, afterEach } from "vitest";
import { render, screen, fireEvent, cleanup } from "@testing-library/react";
import { PersianDatePicker, Button, ErrorBox, Empty } from "./ui";
afterEach(cleanup);
describe("shared accessibility components", () => {
  it("uses Jalali day/month/year and emits ISO dates", () => {
    const onChange = vi.fn();
    render(
      <PersianDatePicker
        min="2026-03-21"
        value="2026-03-21"
        onChange={onChange}
      />,
    );
    fireEvent.change(screen.getByLabelText("روز"), { target: { value: "2" } });
    expect(onChange).toHaveBeenCalledWith("2026-03-22");
  });
  it("disables busy buttons to prevent double submit", () => {
    render(<Button busy>ذخیره</Button>);
    expect((screen.getByRole("button") as HTMLButtonElement).disabled).toBe(
      true,
    );
  });
  it("offers retry on failure", () => {
    const retry = vi.fn();
    render(<ErrorBox error={new Error("ارتباط ناموفق")} retry={retry} />);
    fireEvent.click(screen.getByRole("button", { name: "تلاش مجدد" }));
    expect(retry).toHaveBeenCalledOnce();
    expect(screen.getByRole("alert").textContent).toContain("ارتباط ناموفق");
  });
});
