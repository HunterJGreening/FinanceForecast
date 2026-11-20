"use client";

import { useEffect, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { api, ApPivotDto, ArPivotDto } from "@/lib/api";
import { formatAud, formatDate } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";

type Side = "ap" | "ar";

export default function PivotPage() {
  const router = useRouter();
  const search = useSearchParams();
  const initial = search.get("side") === "ar" ? "ar" : "ap";
  const [side, setSide] = useState<Side>(initial);
  const [ap, setAp] = useState<ApPivotDto | null>(null);
  const [ar, setAr] = useState<ArPivotDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  function goBack() {
    // Prefer real browser history (AR, AP, Cashflow, etc.).
    if (typeof window !== "undefined") {
      try {
        const ref = document.referrer;
        if (ref) {
          const origin = window.location.origin;
          if (new URL(ref).origin === origin) {
            router.back();
            return;
          }
        }
      } catch {
        // fall through
      }
    }
    router.push(side === "ar" ? "/ar" : "/ap");
  }

  useEffect(() => {
    setSide(search.get("side") === "ar" ? "ar" : "ap");
  }, [search]);

  useEffect(() => {
    setLoading(true);
    Promise.all([api.getApPivot(), api.getArPivot()])
      .then(([apSheet, arSheet]) => {
        setAp(apSheet);
        setAr(arSheet);
      })
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));
  }, []);

  if (loading) return <LoadingState label="Loading pivot…" />;

  const sheet = side === "ap" ? ap : ar;
  if (!sheet) return <ErrorState message={error ?? "No pivot data"} />;

  return (
    <div className="mx-auto max-w-[1400px] px-3 py-6">
      <PageHeader
        title="AR / AP pivot"
        description="Party × week outstanding. AP uses Outstanding AUD. Hold / Exclude omitted."
        actions={
          <div className="flex gap-2">
            <Button variant="secondary" onClick={goBack} title="Go back to the previous page">
              Back
            </Button>
            <Button variant={side === "ap" ? "primary" : "secondary"} onClick={() => setSide("ap")}>
              AP
            </Button>
            <Button variant={side === "ar" ? "primary" : "secondary"} onClick={() => setSide("ar")}>
              AR
            </Button>
          </div>
        }
      />
      {error ? <ErrorState message={error} /> : null}
      <Panel className="scroll-x-touch p-2">
        <table className="w-full min-w-[900px] text-left text-xs">
          <thead>
            <tr className="border-b border-border text-muted">
              <th className="p-2">{side === "ap" ? "Vendor" : "Customer"}</th>
              {sheet.weekCommencingDates.map((d, i) => (
                <th key={d} className="p-2 text-right">
                  W{i + 1}
                  <div>{formatDate(d)}</div>
                </th>
              ))}
              <th className="p-2 text-right">Beyond</th>
              <th className="p-2 text-right">Total</th>
            </tr>
          </thead>
          <tbody>
            {side === "ap"
              ? (ap?.rows ?? []).map((r) => (
                  <tr key={r.vendorName} className="border-b border-border/50">
                    <td className="p-2 font-medium">{r.vendorName}</td>
                    {r.weeks.map((a, i) => (
                      <td key={i} className="p-2 text-right">
                        {a ? formatAud(a) : "—"}
                      </td>
                    ))}
                    <td className="p-2 text-right">{r.beyond ? formatAud(r.beyond) : "—"}</td>
                    <td className="p-2 text-right font-medium">{formatAud(r.total)}</td>
                  </tr>
                ))
              : (ar?.rows ?? []).map((r) => (
                  <tr key={r.customerName} className="border-b border-border/50">
                    <td className="p-2 font-medium">{r.customerName}</td>
                    {r.weeks.map((a, i) => (
                      <td key={i} className="p-2 text-right">
                        {a ? formatAud(a) : "—"}
                      </td>
                    ))}
                    <td className="p-2 text-right">{r.beyond ? formatAud(r.beyond) : "—"}</td>
                    <td className="p-2 text-right font-medium">{formatAud(r.total)}</td>
                  </tr>
                ))}
          </tbody>
        </table>
      </Panel>
    </div>
  );
}
