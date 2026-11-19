"use client";

import type { ReactNode } from "react";
import { cn } from "@/lib/utils";

export function ControlChip({
  active,
  onClick,
  children,
  disabled,
}: {
  active?: boolean;
  onClick: () => void;
  children: ReactNode;
  disabled?: boolean;
}) {
  return (
    <button
      type="button"
      disabled={disabled}
      onClick={onClick}
      className={cn(
        "min-h-9 rounded-md px-2.5 py-1.5 text-xs transition disabled:opacity-40 sm:min-h-0 sm:py-1",
        active
          ? "bg-accent-soft font-medium text-accent shadow-glow"
          : "border border-border text-muted hover:bg-surface hover:text-foreground",
      )}
    >
      {children}
    </button>
  );
}

export function ViewControlsBar({
  label = "Customize",
  children,
}: {
  label?: string;
  children: ReactNode;
}) {
  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2 rounded-md border border-border bg-surface-2 px-3 py-2">
      <span className="text-[10px] uppercase tracking-[0.12em] text-muted">{label}</span>
      {children}
    </div>
  );
}

export function ControlGroup({
  label,
  children,
}: {
  label: string;
  children: ReactNode;
}) {
  return (
    <div className="flex flex-wrap items-center gap-1.5">
      <span className="mr-0.5 text-[10px] uppercase tracking-wide text-muted">{label}</span>
      {children}
    </div>
  );
}
