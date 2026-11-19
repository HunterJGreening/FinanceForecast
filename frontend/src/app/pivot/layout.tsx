import { Suspense } from "react";
import { LoadingState } from "@/components/ui/panel";

export default function PivotLayout({ children }: { children: React.ReactNode }) {
  return <Suspense fallback={<LoadingState label="Loading pivot…" />}>{children}</Suspense>;
}
