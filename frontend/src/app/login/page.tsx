"use client";

import Link from "next/link";
import { FormEvent, Suspense, useEffect, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { useAuth } from "@/components/auth-provider";
import {
  AuthLayout,
  authFieldClass,
  authPrimaryBtnClass,
} from "@/components/auth-layout";
import { ApiError } from "@/lib/api";
import { Eye, EyeOff } from "lucide-react";

function LoginForm() {
  const { login, completeMfa, user, ready } = useAuth();
  const router = useRouter();
  const search = useSearchParams();
  const next = search.get("next") || "/dashboard";

  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [remember, setRemember] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [mfaToken, setMfaToken] = useState<string | null>(null);
  const [mfaCode, setMfaCode] = useState("");

  useEffect(() => {
    if (ready && user && !mfaToken) {
      router.replace(next.startsWith("/") ? next : "/dashboard");
    }
  }, [ready, user, next, router, mfaToken]);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      void remember;
      if (mfaToken) {
        await completeMfa(mfaToken, mfaCode.trim());
        router.replace(next.startsWith("/") ? next : "/dashboard");
        return;
      }
      const result = await login(email.trim(), password);
      if (result.mfaRequired && result.mfaToken) {
        setMfaToken(result.mfaToken);
        return;
      }
      router.replace(next.startsWith("/") ? next : "/dashboard");
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Could not sign in.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthLayout headline="Log in to Dynamic Forecast Hub">
      <form onSubmit={onSubmit} className="space-y-4">
        {mfaToken ? (
          <label className="block">
            <span className="text-sm font-medium text-[#1d1f24]">Authenticator code</span>
            <input
              type="text"
              inputMode="numeric"
              autoComplete="one-time-code"
              required
              value={mfaCode}
              onChange={(e) => setMfaCode(e.target.value)}
              className={authFieldClass}
              placeholder="6-digit code or recovery code"
            />
          </label>
        ) : (
          <>
            <label className="block">
              <span className="text-sm font-medium text-[#1d1f24]">Email</span>
              <input
                type="email"
                autoComplete="email"
                required
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                className={authFieldClass}
              />
            </label>

            <label className="block">
              <span className="text-sm font-medium text-[#1d1f24]">Password</span>
              <div className="relative">
                <input
                  type={showPassword ? "text" : "password"}
                  autoComplete="current-password"
                  required
                  minLength={8}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  className={`${authFieldClass} pr-16`}
                />
                <button
                  type="button"
                  onClick={() => setShowPassword((v) => !v)}
                  className="absolute inset-y-0 right-0 flex items-center gap-1 px-3 text-sm text-[#5c616b] hover:text-accent"
                  aria-label={showPassword ? "Hide password" : "Show password"}
                >
                  {showPassword ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
                  <span className="hidden sm:inline">{showPassword ? "Hide" : "Show"}</span>
                </button>
              </div>
            </label>

            <label className="flex items-start gap-2.5 pt-0.5 text-sm text-[#1d1f24]">
              <input
                type="checkbox"
                checked={remember}
                onChange={(e) => setRemember(e.target.checked)}
                className="mt-0.5 h-4 w-4 rounded border-[#cfd2d8] accent-accent"
              />
              <span>Save email and login method on this device</span>
            </label>
          </>
        )}

        {error ? <p className="text-sm text-danger">{error}</p> : null}

        <button type="submit" disabled={busy} className={authPrimaryBtnClass}>
          {busy ? "Please wait…" : mfaToken ? "Verify" : "Log in"}
        </button>
      </form>

      <p className="mt-6 text-center text-sm text-[#5c616b]">
        <Link href="/forgot-password" className="font-medium text-accent underline-offset-2 hover:underline">
          Forgot password?
        </Link>
        {" · "}
        <Link href="/confirm-email" className="font-medium text-accent underline-offset-2 hover:underline">
          Confirm email
        </Link>
      </p>

      <p className="mt-4 text-center text-sm text-[#5c616b]">
        No account?{" "}
        <Link href="/register" className="font-medium text-accent underline-offset-2 hover:underline">
          Sign up
        </Link>
      </p>
    </AuthLayout>
  );
}

export default function LoginPage() {
  return (
    <Suspense
      fallback={
        <div className="flex min-h-screen items-center justify-center bg-[#f7f7f8] text-sm text-muted">
          Loading…
        </div>
      }
    >
      <LoginForm />
    </Suspense>
  );
}
