"use client";

import { useEffect, useState } from "react";
import { usePathname, useRouter } from "next/navigation";
import { useAuth } from "@/components/auth-provider";

const PUBLIC_PATHS = new Set([
  "/",
  "/login",
  "/register",
  "/forgot-password",
  "/subscriptions",
  "/about",
  "/why-us",
  "/support",
]);

function isPublicPath(pathname: string) {
  return PUBLIC_PATHS.has(pathname);
}

export function ProductGate({ children }: { children: React.ReactNode }) {
  const { user, ready } = useAuth();
  const pathname = usePathname();
  const router = useRouter();
  const [allowed, setAllowed] = useState(false);

  useEffect(() => {
    if (!ready) return;
    if (isPublicPath(pathname)) {
      setAllowed(true);
      return;
    }
    if (!user) {
      setAllowed(false);
      router.replace(`/login?next=${encodeURIComponent(pathname)}`);
      return;
    }
    setAllowed(true);
  }, [ready, user, pathname, router]);

  if (!ready) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-white text-sm text-muted">
        Loading…
      </div>
    );
  }

  if (!isPublicPath(pathname) && !user) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-white text-sm text-muted">
        Redirecting to sign in…
      </div>
    );
  }

  if (!allowed && !isPublicPath(pathname)) {
    return null;
  }

  return <>{children}</>;
}
