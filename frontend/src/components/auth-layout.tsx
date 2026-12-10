"use client";

import Link from "next/link";

export function AuthLayout({
  children,
  headline,
}: {
  children: React.ReactNode;
  headline: string;
}) {
  return (
    <div className="flex min-h-screen flex-col bg-[#f7f7f8] text-foreground">
      <header className="flex items-center justify-between px-5 py-4 sm:px-8">
        <Link href="/login" className="flex items-center gap-2">
          <span
            className="inline-flex h-7 w-7 items-center justify-center rounded-sm bg-accent text-[11px] font-bold text-white"
            aria-hidden
          >
            DF
          </span>
          <span className="font-display text-sm font-semibold tracking-tight text-accent sm:text-base">
            Dynamic Forecast Hub
          </span>
        </Link>
        <a
          href="mailto:support@example.com"
          className="rounded-md border border-[#d5d7db] bg-white px-3 py-1.5 text-sm text-[#1d1f24] transition hover:bg-[#f0f1f3]"
        >
          Support
        </a>
      </header>

      <main className="flex flex-1 flex-col items-center px-4 pb-10 pt-6 sm:pt-10">
        <div className="w-full max-w-[400px]">
          <h1 className="text-center font-display text-[1.65rem] font-semibold leading-snug tracking-tight text-[#1d1f24] sm:text-[1.85rem]">
            {headline}
          </h1>
          <div className="mt-8">{children}</div>
        </div>
      </main>

      <footer className="border-t border-[#e6e7eb] px-4 py-5">
        <ul className="mx-auto flex max-w-5xl flex-wrap items-center justify-center gap-x-3 gap-y-2 text-xs text-[#5c616b]">
          <li>
            <Link href="/register" className="hover:text-accent">
              Get started
            </Link>
          </li>
          <li className="text-[#c5c8ce]">|</li>
          <li>© {new Date().getFullYear()} Dynamic Forecast Hub</li>
        </ul>
      </footer>
    </div>
  );
}

export const authFieldClass =
  "mt-1.5 w-full rounded-md border border-[#cfd2d8] bg-white px-3 py-2.5 text-sm text-[#1d1f24] outline-none transition placeholder:text-[#9aa0a8] focus:border-accent focus:ring-2 focus:ring-accent/15";

export const authPrimaryBtnClass =
  "inline-flex min-h-11 w-full items-center justify-center rounded-md bg-accent px-4 text-sm font-semibold text-white transition hover:bg-[#121e48] disabled:opacity-50";
