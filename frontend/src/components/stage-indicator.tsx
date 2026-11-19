"use client";

import { useEffect, useState } from "react";
import { api, PipelineStatus } from "@/lib/api";
import { cn } from "@/lib/utils";

export function StageIndicator() {
  const [status, setStatus] = useState<PipelineStatus | null>(null);

  useEffect(() => {
    let active = true;
    const load = () =>
      api
        .pipeline()
        .then((s) => {
          if (active) setStatus(s);
        })
        .catch(() => {
          if (active) setStatus(null);
        });
    load();
    const id = setInterval(load, 8000);
    return () => {
      active = false;
      clearInterval(id);
    };
  }, []);

  const stages = status?.stages ?? ["Import", "Review", "Forecast", "Dashboard"];
  const current = status?.stage ?? "Import";
  const currentIdx = stages.indexOf(current);

  return (
    <div className="flex flex-wrap items-center gap-1.5">
      {stages.map((stage, idx) => {
        const active = stage === current;
        const done = idx < currentIdx;
        return (
          <div key={stage} className="flex items-center gap-1.5">
            <span
              className={cn(
                "rounded px-2 py-1 text-[11px] font-medium tracking-wide transition",
                active && "bg-accent text-white shadow-glow",
                done && !active && "bg-gold-soft text-warning",
                !done && !active && "bg-surface text-muted",
              )}
            >
              {stage}
            </span>
            {idx < stages.length - 1 ? (
              <span className="text-muted/35">/</span>
            ) : null}
          </div>
        );
      })}
    </div>
  );
}
