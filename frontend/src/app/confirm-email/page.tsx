"use client";

import Link from "next/link";
import { FormEvent, Suspense, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import {
  AuthLayout,
  authFieldClass,
  authPrimaryBtnClass,
} from "@/components/auth-layout";
import { api, ApiError } from "@/lib/api";

function ConfirmEmailForm() {
  const router = useRouter();
  const search = useSearchParams();
  const [email, setEmail] = useState(search.get("email") ?? "");
  const [token, setToken] = useState("");
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function onConfirm(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      const result = await api.authConfirmEmail({ email: email.trim(), token: token.trim() });
      setMessage(result.message);
      setTimeout(() => router.push("/login"), 1200);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Could not confirm email.");
    } finally {
      setBusy(false);
    }
  }

  async function onResend() {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      const result = await api.authResendConfirmation({ email: email.trim() });
      setMessage(result.message);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Could not resend code.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthLayout headline="Confirm your email">
      <form onSubmit={onConfirm} className="space-y-4">
        <label className="block">
          <span className="text-sm font-medium text-[#1d1f24]">Email</span>
          <input
            type="email"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            className={authFieldClass}
          />
        </label>
        <label className="block">
          <span className="text-sm font-medium text-[#1d1f24]">Confirmation code</span>
          <input
            type="text"
            required
            value={token}
            onChange={(e) => setToken(e.target.value)}
            className={authFieldClass}
            placeholder="Code from email (API console in local Dev)"
          />
        </label>
        {error ? <p className="text-sm text-danger">{error}</p> : null}
        {message ? <p className="text-sm text-success">{message}</p> : null}
        <button type="submit" disabled={busy} className={authPrimaryBtnClass}>
          {busy ? "Working…" : "Confirm email"}
        </button>
        <button
          type="button"
          disabled={busy || !email.trim()}
          onClick={() => void onResend()}
          className="w-full text-sm font-medium text-accent underline-offset-2 hover:underline"
        >
          Resend confirmation code
        </button>
      </form>
      <p className="mt-8 text-center text-sm text-[#5c616b]">
        <Link href="/login" className="font-medium text-accent underline-offset-2 hover:underline">
          Back to log in
        </Link>
      </p>
    </AuthLayout>
  );
}

export default function ConfirmEmailPage() {
  return (
    <Suspense
      fallback={
        <div className="flex min-h-screen items-center justify-center bg-[#f7f7f8] text-sm text-muted">
          Loading…
        </div>
      }
    >
      <ConfirmEmailForm />
    </Suspense>
  );
}
