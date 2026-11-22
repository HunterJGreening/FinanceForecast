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
        <Link href="/" className="flex items-center gap-2">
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
            <Link href="/about" className="hover:text-accent">
              About
            </Link>
          </li>
          <li className="text-[#c5c8ce]">|</li>
          <li>
            <Link href="/why-us" className="hover:text-accent">
              Why us
            </Link>
          </li>
          <li className="text-[#c5c8ce]">|</li>
          <li>
            <Link href="/subscriptions" className="hover:text-accent">
              Subscriptions
            </Link>
          </li>
          <li className="text-[#c5c8ce]">|</li>
          <li>
            <Link href="/support" className="hover:text-accent">
              Support
            </Link>
          </li>
          <li className="text-[#c5c8ce]">|</li>
          <li>© {new Date().getFullYear()} Dynamic Forecast Hub</li>
        </ul>
      </footer>
    </div>
  );
}

export function AuthSocialButtons() {
  return (
    <div className="space-y-2.5">
      {[
        { label: "Continue with Google", icon: GoogleIcon },
        { label: "Continue with Apple", icon: AppleIcon },
        { label: "Continue with GitHub", icon: GitHubIcon },
      ].map((item) => (
        <button
          key={item.label}
          type="button"
          disabled
          title="Coming soon"
          className="flex w-full items-center justify-center gap-2.5 rounded-md border border-[#d5d7db] bg-white px-3 py-2.5 text-sm font-medium text-[#1d1f24] opacity-90"
        >
          <item.icon />
          {item.label}
        </button>
      ))}
      <div className="relative py-3">
        <div className="absolute inset-x-0 top-1/2 h-px bg-[#e6e7eb]" />
      </div>
    </div>
  );
}

export const authFieldClass =
  "mt-1.5 w-full rounded-md border border-[#cfd2d8] bg-white px-3 py-2.5 text-sm text-[#1d1f24] outline-none transition placeholder:text-[#9aa0a8] focus:border-accent focus:ring-2 focus:ring-accent/15";

export const authPrimaryBtnClass =
  "inline-flex min-h-11 w-full items-center justify-center rounded-md bg-accent px-4 text-sm font-semibold text-white transition hover:bg-[#121e48] disabled:opacity-50";

function GoogleIcon() {
  return (
    <svg width="18" height="18" viewBox="0 0 18 18" aria-hidden>
      <path
        fill="#4285F4"
        d="M17.64 9.2c0-.637-.057-1.251-.164-1.84H9v3.481h4.844a4.14 4.14 0 0 1-1.796 2.716v2.259h2.908c1.702-1.567 2.684-3.875 2.684-6.615Z"
      />
      <path
        fill="#34A853"
        d="M9 18c2.43 0 4.467-.806 5.956-2.18l-2.908-2.259c-.806.54-1.837.86-3.048.86-2.344 0-4.328-1.584-5.036-3.711H.957v2.332A8.997 8.997 0 0 0 9 18Z"
      />
      <path
        fill="#FBBC05"
        d="M3.964 10.71A5.41 5.41 0 0 1 3.682 9c0-.593.102-1.17.282-1.71V4.958H.957A8.997 8.997 0 0 0 0 9c0 1.452.348 2.827.957 4.042l3.007-2.332Z"
      />
      <path
        fill="#EA4335"
        d="M9 3.58c1.321 0 2.508.454 3.44 1.345l2.582-2.58C13.463.891 11.426 0 9 0A8.997 8.997 0 0 0 .957 4.958L3.964 7.29C4.672 5.163 6.656 3.58 9 3.58Z"
      />
    </svg>
  );
}

function AppleIcon() {
  return (
    <svg width="16" height="18" viewBox="0 0 16 18" aria-hidden fill="currentColor">
      <path d="M13.03 9.4c-.02-2.1 1.72-3.11 1.8-3.16-1-1.45-2.52-1.65-3.06-1.67-1.3-.13-2.54.77-3.2.77-.66 0-1.68-.75-2.76-.73-1.42.02-2.73.83-3.46 2.1-1.48 2.56-.38 6.35 1.06 8.43.7 1.02 1.55 2.16 2.65 2.12 1.07-.04 1.47-.69 2.76-.69 1.29 0 1.65.69 2.77.67 1.15-.02 1.87-1.03 2.57-2.05.8-1.18 1.13-2.32 1.15-2.38-.03-.01-2.2-.84-2.22-3.34ZM10.7 3.1c.58-.71.98-1.69.87-2.67-.84.03-1.86.56-2.46 1.27-.54.63-1.01 1.63-.88 2.59.93.07 1.89-.47 2.47-1.19Z" />
    </svg>
  );
}

function GitHubIcon() {
  return (
    <svg width="18" height="18" viewBox="0 0 16 16" aria-hidden fill="currentColor">
      <path d="M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82.64-.18 1.32-.27 2-.27.68 0 1.36.09 2 .27 1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.013 8.013 0 0 0 16 8c0-4.42-3.58-8-8-8Z" />
    </svg>
  );
}
