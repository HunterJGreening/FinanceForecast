"use client";

import { usePathname } from "next/navigation";
import { AppShell } from "@/components/app-shell";
import { MarketingShell } from "@/components/marketing-shell";
import { ProductGate } from "@/components/product-gate";

const AUTH_PATHS = new Set(["/login", "/register", "/forgot-password"]);

const MARKETING_EXACT = new Set(["/", "/subscriptions", "/about", "/why-us", "/support"]);

export function ShellRouter({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const isAuth = AUTH_PATHS.has(pathname);
  const isMarketing = MARKETING_EXACT.has(pathname);

  return (
    <ProductGate>
      {isAuth ? (
        <>{children}</>
      ) : isMarketing ? (
        <MarketingShell>{children}</MarketingShell>
      ) : (
        <AppShell>{children}</AppShell>
      )}
    </ProductGate>
  );
}
