"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { cn } from "@/lib/utils";

const links = [
  { href: "/#product", label: "Product" },
  { href: "/why-us", label: "Why us" },
  { href: "/subscriptions", label: "Subscriptions" },
  { href: "/about", label: "About" },
  { href: "/support", label: "Support" },
  { href: "/login", label: "Log in" },
];

export function MarketingShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const isHome = pathname === "/";

  return (
    <div className={cn("min-h-screen text-foreground", isHome ? "bg-[#0a1024]" : "bg-white")}>
      <header
        className={cn(
          "sticky top-0 z-40 backdrop-blur-md gold-hairline pt-[env(safe-area-inset-top)]",
          isHome
            ? "border-b border-white/10 bg-[#0a1024]/75"
            : "border-b border-border/60 bg-white/90",
        )}
      >
        <div className="mx-auto flex w-full max-w-6xl items-center justify-between gap-4 px-4 py-4 sm:px-6">
          <Link href="/" className="min-w-0">
            <p
              className={cn(
                "font-display text-xl font-semibold tracking-tight sm:text-2xl",
                isHome ? "text-white" : "text-accent",
              )}
            >
              Dynamic Forecast Hub
            </p>
          </Link>
          <nav className="flex flex-wrap items-center justify-end gap-0.5 sm:gap-1">
            {links.map((item) => {
              const active = item.href.startsWith("/#")
                ? pathname === "/"
                : pathname === item.href || pathname.startsWith(`${item.href}/`);
              return (
                <Link
                  key={item.href}
                  href={item.href}
                  className={cn(
                    "rounded-md px-2 py-2 text-sm transition sm:px-3",
                    isHome
                      ? active
                        ? "font-medium text-white"
                        : "text-white/65 hover:text-white"
                      : active
                        ? "font-medium text-accent"
                        : "text-muted hover:text-foreground",
                  )}
                >
                  {item.label}
                </Link>
              );
            })}
            <Link
              href="/register"
              className="ml-1 rounded-md bg-gold px-3 py-2 text-sm font-medium text-accent shadow-sm transition hover:brightness-95 sm:ml-2"
            >
              Get started
            </Link>
          </nav>
        </div>
      </header>
      <main>{children}</main>
    </div>
  );
}
