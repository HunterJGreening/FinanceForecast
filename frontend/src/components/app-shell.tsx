"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { usePathname, useRouter } from "next/navigation";
import { Menu, User, X } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { DataSourceBadge } from "@/components/data-source-badge";
import { DataRibbon } from "@/components/data-ribbon";
import { cn } from "@/lib/utils";

/** Core day-to-day path — always visible on the top bar (md+). */
const primaryNav = [
  { href: "/dashboard", label: "Dashboard" },
  { href: "/forecasts", label: "Cashflow" },
  { href: "/ar", label: "AR Review" },
  { href: "/ap", label: "AP Review" },
];

/** Overflow menu, grouped for scanning. */
const moreNavGroups: { title: string; items: { href: string; label: string }[] }[] = [
  {
    title: "Cash planning",
    items: [
      { href: "/bank", label: "Bank Transactions" },
      { href: "/actuals", label: "Actuals" },
      { href: "/variance", label: "Variance" },
      { href: "/snapshots", label: "Snapshots" },
    ],
  },
  {
    title: "Tools",
    items: [
      { href: "/rules", label: "Rules" },
      { href: "/imports", label: "Demo Import" },
    ],
  },
  {
    title: "System",
    items: [
      { href: "/data-sources", label: "Data Sources" },
      { href: "/edit-columns", label: "Edit Columns" },
      { href: "/setup", label: "Setup" },
      { href: "/storage", label: "Storage" },
      { href: "/audit", label: "Audit" },
      { href: "/profile", label: "Profile" },
    ],
  },
];

const moreNav = moreNavGroups.flatMap((g) => g.items);

function navActive(pathname: string, href: string) {
  return href === "/dashboard" ? pathname === "/dashboard" : pathname.startsWith(href);
}

export function AppShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { user, logout } = useAuth();
  const [menuOpen, setMenuOpen] = useState(false);
  const [accountOpen, setAccountOpen] = useState(false);
  const menuRef = useRef<HTMLDivElement>(null);
  const accountRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    setMenuOpen(false);
    setAccountOpen(false);
  }, [pathname]);

  useEffect(() => {
    function onPointerDown(e: PointerEvent) {
      if (!menuRef.current?.contains(e.target as Node)) setMenuOpen(false);
      if (!accountRef.current?.contains(e.target as Node)) setAccountOpen(false);
    }
    if (menuOpen || accountOpen) document.addEventListener("pointerdown", onPointerDown);
    return () => document.removeEventListener("pointerdown", onPointerDown);
  }, [menuOpen, accountOpen]);

  useEffect(() => {
    if (!menuOpen) return;
    const prev = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => {
      document.body.style.overflow = prev;
    };
  }, [menuOpen]);

  const moreActive = moreNav.some((item) => navActive(pathname, item.href));

  return (
    <div className="app-shell min-h-screen">
      <header className="sticky top-0 z-40 border-b border-border/70 bg-white gold-hairline isolate pt-[env(safe-area-inset-top)]">
        <div className="mx-auto flex w-full items-center justify-between gap-2 bg-white px-3 py-2.5 sm:gap-4 sm:py-3 md:px-4">
          <div className="flex min-w-0 items-center gap-3 lg:gap-5">
            <Link href="/dashboard" className="min-w-0 shrink">
              <p className="font-display text-lg font-semibold tracking-tight text-accent sm:text-xl">
                <span className="sm:hidden">Forecast Hub</span>
                <span className="hidden sm:inline">Dynamic Forecast Hub</span>
              </p>
            </Link>
            <nav className="hidden items-center gap-0.5 md:flex lg:gap-1">
              {primaryNav.map((item) => {
                const active = navActive(pathname, item.href);
                return (
                  <Link
                    key={item.href}
                    href={item.href}
                    className={cn(
                      "rounded-md px-2 py-1.5 text-sm transition lg:px-2.5",
                      active
                        ? "bg-accent-soft font-medium text-accent shadow-glow"
                        : "text-muted hover:bg-surface hover:text-foreground",
                    )}
                  >
                    {item.label}
                  </Link>
                );
              })}
            </nav>
          </div>

          <div className="flex shrink-0 items-center gap-2 sm:gap-3">
            <DataSourceBadge />
            <div className="relative" ref={accountRef}>
              <button
                type="button"
                aria-label="Account menu"
                aria-expanded={accountOpen}
                onClick={() => setAccountOpen((o) => !o)}
                className={cn(
                  "inline-flex h-10 items-center gap-2 rounded-md border border-border bg-surface-2 px-2.5 text-foreground transition hover:border-gold/40 hover:bg-accent-soft sm:h-9",
                  accountOpen && "border-gold/50 bg-accent-soft text-accent",
                )}
              >
                <User className="h-4 w-4" />
                <span className="hidden max-w-[8rem] truncate text-xs font-medium sm:inline">
                  {user?.displayName ?? "Account"}
                </span>
              </button>
              {accountOpen ? (
                <div className="absolute right-0 z-50 mt-2 w-52 overflow-hidden rounded-lg border border-border bg-surface-2 shadow-glow animate-fade-up">
                  <div className="border-b border-border px-3 py-2">
                    <p className="truncate text-sm font-medium text-accent">{user?.displayName}</p>
                    <p className="truncate font-data text-xs text-muted">{user?.email}</p>
                  </div>
                  <Link
                    href="/profile"
                    className="block px-3 py-2.5 text-sm text-foreground hover:bg-surface"
                  >
                    Profile
                  </Link>
                  <button
                    type="button"
                    className="block w-full px-3 py-2.5 text-left text-sm text-foreground hover:bg-surface"
                    onClick={() => {
                      void logout().then(() => router.replace("/"));
                    }}
                  >
                    Sign out
                  </button>
                </div>
              ) : null}
            </div>
            <div className="relative" ref={menuRef}>
              <button
                type="button"
                aria-label={menuOpen ? "Close menu" : "Open menu"}
                aria-expanded={menuOpen}
                onClick={() => setMenuOpen((o) => !o)}
                className={cn(
                  "inline-flex h-10 w-10 items-center justify-center rounded-md border border-border bg-surface-2 text-foreground transition hover:bg-accent-soft hover:border-gold/40 sm:h-9 sm:w-9",
                  (menuOpen || moreActive) && "border-gold/50 bg-accent-soft text-accent",
                )}
              >
                {menuOpen ? <X className="h-4 w-4" /> : <Menu className="h-4 w-4" />}
              </button>
              {menuOpen ? (
                <>
                  <div
                    className="fixed inset-0 z-40 bg-black/25 md:hidden"
                    aria-hidden
                    onClick={() => setMenuOpen(false)}
                  />
                  <div className="fixed inset-x-3 top-[calc(env(safe-area-inset-top)+3.25rem)] z-50 max-h-[min(75vh,36rem)] overflow-auto rounded-lg border border-border bg-surface-2 shadow-glow animate-fade-up backdrop-blur-xl sm:absolute sm:inset-x-auto sm:right-0 sm:top-auto sm:mt-2 sm:max-h-[min(80vh,28rem)] sm:w-60 sm:overflow-auto">
                    <nav className="flex flex-col p-1 pb-[max(0.5rem,env(safe-area-inset-bottom))]">
                      <div className="px-2.5 py-2 md:hidden">
                        <p className="mb-1 text-[10px] uppercase tracking-wide text-muted">Main</p>
                        {primaryNav.map((item) => {
                          const active = navActive(pathname, item.href);
                          return (
                            <Link
                              key={item.href}
                              href={item.href}
                              className={cn(
                                "block rounded-md px-2.5 py-2.5 text-sm",
                                active
                                  ? "bg-accent-soft font-medium text-accent"
                                  : "text-foreground hover:bg-surface",
                              )}
                            >
                              {item.label}
                            </Link>
                          );
                        })}
                      </div>
                      {moreNavGroups.map((group, index) => (
                        <div
                          key={group.title}
                          className={cn(
                            "px-2.5 py-2",
                            index === 0 ? "border-t border-border md:border-t-0" : "border-t border-border",
                          )}
                        >
                          <p className="mb-1 text-[10px] uppercase tracking-wide text-muted">
                            {group.title}
                          </p>
                          {group.items.map((item) => {
                            const active = navActive(pathname, item.href);
                            return (
                              <Link
                                key={item.href}
                                href={item.href}
                                className={cn(
                                  "block rounded-md px-2.5 py-2.5 text-sm",
                                  active
                                    ? "bg-accent-soft font-medium text-accent"
                                    : "text-foreground hover:bg-surface",
                                )}
                              >
                                {item.label}
                              </Link>
                            );
                          })}
                        </div>
                      ))}
                    </nav>
                  </div>
                </>
              ) : null}
            </div>
          </div>
        </div>
        <DataRibbon />
      </header>
      <main className="app-main mx-auto w-full max-w-[100vw] px-3 py-4 md:px-4">{children}</main>
    </div>
  );
}
