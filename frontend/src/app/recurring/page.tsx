"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { LoadingState } from "@/components/ui/panel";

/** Planned cash merged into Manual Adjustments. */
export default function RecurringRedirectPage() {
  const router = useRouter();
  useEffect(() => {
    router.replace("/adjustments");
  }, [router]);
  return <LoadingState label="Opening Manual Adjustments…" />;
}
