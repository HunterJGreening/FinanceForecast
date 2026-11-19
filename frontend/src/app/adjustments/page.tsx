"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { LoadingState } from "@/components/ui/panel";

/** Manual adjustments are edited on Adjusted Forecast (click week cells), not a separate page. */
export default function AdjustmentsRedirectPage() {
  const router = useRouter();
  useEffect(() => {
    router.replace("/forecasts");
  }, [router]);
  return <LoadingState label="Open Adjusted Forecast to edit week amounts…" />;
}
