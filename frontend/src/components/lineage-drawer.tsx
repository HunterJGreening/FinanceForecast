"use client";

import { useEffect, useState } from "react";
import { createPortal } from "react-dom";
import { X } from "lucide-react";
import { api, LineagePathDto } from "@/lib/api";
import { formatAud } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { LoadingState, ErrorState } from "@/components/ui/panel";

export function LineageDrawer({
  entityType,
  entityId,
  onClose,
}: {
  entityType: string;
  entityId: string;
  onClose: () => void;
}) {
  const [data, setData] = useState<LineagePathDto | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [mounted, setMounted] = useState(false);

  useEffect(() => {
    setMounted(true);
  }, []);

  useEffect(() => {
    setLoading(true);
    setError(null);
    api
      .lineage(entityType, entityId)
      .then(setData)
      .catch((e) => setError(e.message ?? "Failed to load lineage"))
      .finally(() => setLoading(false));
  }, [entityType, entityId]);

  useEffect(() => {
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") onClose();
    }
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, [onClose]);

  if (!mounted) return null;

  return createPortal(
    <div
      className="fixed inset-0 z-[200] flex justify-end bg-[rgba(18,26,54,0.35)] backdrop-blur-[2px]"
      onClick={onClose}
    >
      <aside
        className="flex h-full w-full max-w-md animate-fade-up flex-col border-l border-border bg-surface-2 pb-[env(safe-area-inset-bottom)] shadow-glow backdrop-blur-xl"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex shrink-0 items-center justify-between gap-3 border-b border-border px-5 py-4 gold-hairline">
          <div className="min-w-0">
            <p className="text-xs uppercase tracking-[0.14em] text-muted">Lineage</p>
            <h2 className="font-display text-xl font-semibold text-accent">Explain path</h2>
          </div>
          <Button
            variant="secondary"
            className="shrink-0"
            onClick={onClose}
            aria-label="Close lineage"
          >
            <X className="h-4 w-4" />
            Close
          </Button>
        </div>
        <div className="min-h-0 flex-1 overflow-y-auto p-5">
          {loading ? <LoadingState label="Tracing sources…" /> : null}
          {error ? <ErrorState message={error} /> : null}
          {data ? (
            <ol className="space-y-3">
              {data.nodes.map((node, idx) => (
                <li
                  key={`${node.entityType}-${node.entityId}`}
                  className="relative rounded-md border border-border bg-surface p-3"
                >
                  <div className="mb-1 flex items-center justify-between gap-2">
                    <span className="text-[11px] font-medium uppercase tracking-wide text-accent">
                      {idx + 1}. {node.entityType}
                    </span>
                    {node.amount != null ? (
                      <span className="font-mono text-sm">{formatAud(node.amount)}</span>
                    ) : null}
                  </div>
                  <p className="text-sm font-medium">{node.label}</p>
                  {node.detail ? <p className="mt-1 text-xs text-muted">{node.detail}</p> : null}
                </li>
              ))}
            </ol>
          ) : null}
        </div>
      </aside>
    </div>,
    document.body,
  );
}
