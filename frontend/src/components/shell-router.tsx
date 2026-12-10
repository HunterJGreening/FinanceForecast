"use client";

import { usePathname } from "next/navigation";
import { AppShell } from "@/components/app-shell";
import { ProductGate } from "@/components/product-gate";

const AUTH_PATHS = new Set(["/login", "/register", "/forgot-password", "/confirm-email"]);

export function ShellRouter({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const isAuth = AUTH_PATHS.has(pathname);

  return (
    <ProductGate>
      {isAuth ? <>{children}</> : <AppShell>{children}</AppShell>}
    </ProductGate>
  );
}
