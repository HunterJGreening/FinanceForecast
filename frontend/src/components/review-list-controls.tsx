"use client";

import { cn } from "@/lib/utils";

export type ReviewGroupMode = "invoice" | "party" | "due";

export function ReviewListControls({
  partyLabel,
  flatLabel = "Invoice",
  groupMode,
  onGroupMode,
}: {
  partyLabel: "Customer" | "Supplier";
  flatLabel?: "Invoice" | "Bill";
  groupMode: ReviewGroupMode;
  onGroupMode: (mode: ReviewGroupMode) => void;
}) {
  const groupOptions: { id: ReviewGroupMode; label: string }[] = [
    { id: "invoice", label: flatLabel },
    { id: "party", label: partyLabel },
    { id: "due", label: "Due window" },
  ];

  return (
    <div className="flex flex-wrap items-end gap-4 border-b border-border px-4 py-3">
      <div>
        <p className="mb-1 text-[10px] uppercase tracking-wide text-muted">Group by</p>
        <div className="flex flex-wrap gap-1">
          {groupOptions.map((opt) => (
            <button
              key={opt.id}
              type="button"
              onClick={() => onGroupMode(opt.id)}
              className={cn(
                "rounded-md px-2.5 py-1 text-sm transition",
                groupMode === opt.id
                  ? "bg-accent-soft font-medium text-accent"
                  : "text-muted hover:bg-surface hover:text-foreground",
              )}
            >
              {opt.label}
            </button>
          ))}
        </div>
      </div>
    </div>
  );
}

export function dueWindowLabel(daysUntilDue: number): string {
  if (daysUntilDue < -30) return "Overdue 30+ days";
  if (daysUntilDue < 0) return "Overdue";
  if (daysUntilDue <= 7) return "Due within 7 days";
  if (daysUntilDue <= 30) return "Due within 30 days";
  return "Due later";
}

export function dueWindowSortKey(label: string): number {
  switch (label) {
    case "Overdue 30+ days":
      return 0;
    case "Overdue":
      return 1;
    case "Due within 7 days":
      return 2;
    case "Due within 30 days":
      return 3;
    default:
      return 4;
  }
}
