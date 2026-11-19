"use client";

import { useCallback, useEffect, useState } from "react";
import { usePathname } from "next/navigation";
import { api, DataSourceStatusDto } from "@/lib/api";
import { useOnDatasetCleared } from "@/lib/dataset-events";
import { cn } from "@/lib/utils";

function labelFor(status: DataSourceStatusDto | null) {
  const source = status?.activeSource;
  switch (source) {
    case "BusinessCentral":
      return {
        title: status?.bcConnected ? "BC · connected" : "Business Central",
        tone: "accent" as const,
      };
    case "ExcelUpload":
      return { title: "Excel · in use", tone: "success" as const };
    case "PaymentHistoryCsv": {
      const ar = status?.csvArFileName;
      const ap = status?.csvApFileName;
      let title = "Payment CSV";
      if (status?.csvConnected) {
        if (ar && ap) title = `CSV · AR · AP`;
        else if (ar) title = `CSV · ${ar}`;
        else if (ap) title = `CSV · ${ap}`;
        else title = `CSV · ${status.csvFileName ?? "connected"}`;
      }
      return { title, tone: "success" as const };
    }
    case "MockBusinessCentral":
      return { title: "Demo mock", tone: "neutral" as const };
    default:
      return { title: "No data yet", tone: "neutral" as const };
  }
}

export function DataSourceBadge() {
  const pathname = usePathname();
  const [status, setStatus] = useState<DataSourceStatusDto | null>(null);

  const load = useCallback(() => {
    api
      .dataSourceStatus()
      .then(setStatus)
      .catch(() => setStatus(null));
  }, []);

  useEffect(() => {
    load();
    const id = setInterval(load, 5000);
    return () => clearInterval(id);
  }, [load, pathname]);

  useOnDatasetCleared(() => {
    setStatus(null);
    load();
  });

  const meta = labelFor(status);
  const tones = {
    accent: "bg-accent-soft text-accent border-accent/30",
    success: "bg-[rgba(47,107,79,0.1)] text-success border-[rgba(47,107,79,0.25)]",
    neutral: "bg-surface text-muted border-border",
  };

  const detail = status?.csvConnected
    ? [
        status.csvArFileName ? `AR ${status.csvArFileName}` : null,
        status.csvApFileName ? `AP ${status.csvApFileName}` : null,
        !status.csvArFileName && !status.csvApFileName && status.csvFileName
          ? status.csvFileName
          : null,
        `AR ${status.csvArCount} · AP ${status.csvApCount}`,
      ]
        .filter(Boolean)
        .join(" · ")
    : status?.latestBatch?.message;

  return (
    <div className="hidden text-right sm:block" title={detail ?? undefined}>
      <p className="text-[10px] uppercase tracking-[0.12em] text-muted">Data source</p>
      <p
        className={cn(
          "mt-0.5 inline-flex items-center rounded border px-2 py-0.5 text-[11px] font-medium",
          tones[meta.tone],
        )}
      >
        {meta.title}
      </p>
    </div>
  );
}
