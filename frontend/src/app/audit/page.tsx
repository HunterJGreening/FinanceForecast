"use client";

import { useEffect, useState } from "react";
import { api, AuditEvent } from "@/lib/api";
import { formatDate } from "@/lib/utils";
import { EmptyState, ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";

export default function AuditPage() {
  const [events, setEvents] = useState<AuditEvent[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api
      .audit()
      .then(setEvents)
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));
  }, []);

  return (
    <div>
      <PageHeader
        title="Audit"
        description="Immutable stream of import, review, forecast, and adjustment actions."
      />
      {error ? <div className="mb-4"><ErrorState message={error} /></div> : null}
      <Panel className="overflow-hidden">
        {loading ? <LoadingState /> : null}
        {!loading && events.length === 0 ? <EmptyState title="No audit events yet" /> : null}
        {events.length > 0 ? (
          <ul className="divide-y divide-border">
            {events.map((e) => (
              <li key={e.id} className="px-4 py-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <p className="text-sm font-medium">{e.action}</p>
                  <p className="text-xs text-muted">{formatDate(e.timestamp)}</p>
                </div>
                <p className="mt-1 text-xs text-muted">
                  {e.actor} · {e.entityType}
                  {e.entityId ? ` · ${e.entityId.slice(0, 8)}…` : ""}
                </p>
              </li>
            ))}
          </ul>
        ) : null}
      </Panel>
    </div>
  );
}
