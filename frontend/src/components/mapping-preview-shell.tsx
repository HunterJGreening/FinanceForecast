"use client";

import { Modal } from "@/components/ui/modal";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";

/** Full-viewport mapping workspace — stays usable after a source is connected. */
export function MappingPreviewShell({
  open,
  title,
  subtitle,
  onClose,
  footer,
  children,
  className,
}: {
  open: boolean;
  title: string;
  subtitle?: string;
  onClose: () => void;
  footer?: React.ReactNode;
  children: React.ReactNode;
  className?: string;
}) {
  if (!open) return null;

  return (
    <Modal onBackdropClick={onClose}>
      <div
        role="dialog"
        aria-modal="true"
        aria-label={title}
        className={cn(
          "flex h-[min(94vh,58rem)] w-full max-w-[min(100vw-1rem,92rem)] flex-col overflow-hidden rounded-lg border border-border bg-surface shadow-panel",
          className,
        )}
        onClick={(e) => e.stopPropagation()}
      >
        <header className="flex shrink-0 flex-wrap items-start justify-between gap-3 border-b border-border bg-surface-2 px-4 py-3 sm:px-5">
          <div className="min-w-0">
            <p className="text-[10px] uppercase tracking-[0.12em] text-muted">Preview mapping</p>
            <h2 className="font-display text-lg font-semibold text-foreground sm:text-xl">{title}</h2>
            {subtitle ? <p className="mt-0.5 text-sm text-muted">{subtitle}</p> : null}
          </div>
          <Button variant="secondary" onClick={onClose}>
            Close
          </Button>
        </header>
        <div className="min-h-0 flex-1 overflow-auto px-4 py-4 sm:px-5">{children}</div>
        {footer ? (
          <footer className="flex shrink-0 flex-wrap items-center justify-between gap-3 border-t border-border bg-surface-2 px-4 py-3 sm:px-5">
            {footer}
          </footer>
        ) : null}
      </div>
    </Modal>
  );
}
