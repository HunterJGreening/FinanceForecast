import { ButtonHTMLAttributes } from "react";
import { cn } from "@/lib/utils";

type Variant = "primary" | "secondary" | "ghost" | "danger";

const styles: Record<Variant, string> = {
  primary:
    "bg-accent text-white hover:bg-[#121e48] shadow-sm hover:shadow-glow",
  secondary:
    "bg-surface-2 text-foreground border border-border hover:border-gold/40 hover:bg-gold-soft",
  ghost: "bg-transparent text-muted hover:bg-accent-soft hover:text-foreground",
  danger: "bg-danger text-white hover:opacity-90",
};

export function Button({
  className,
  variant = "primary",
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant }) {
  return (
    <button
      className={cn(
        "inline-flex min-h-10 items-center justify-center gap-2 rounded-md px-3 py-2 text-sm font-medium transition disabled:opacity-50 sm:min-h-0 sm:py-1.5",
        styles[variant],
        className,
      )}
      {...props}
    />
  );
}
