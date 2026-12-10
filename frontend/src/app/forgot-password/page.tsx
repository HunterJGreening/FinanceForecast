"use client";

import Link from "next/link";
import { FormEvent, useState } from "react";
import { useRouter } from "next/navigation";
import {
  AuthLayout,
  authFieldClass,
  authPrimaryBtnClass,
} from "@/components/auth-layout";
import { ApiError, api } from "@/lib/api";

export default function ForgotPasswordPage() {
  const router = useRouter();
  const [email, setEmail] = useState("");
  const [token, setToken] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [step, setStep] = useState<"request" | "reset">("request");
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function onRequest(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setMessage(null);
    setBusy(true);
    try {
      const result = await api.authForgotPassword({ email: email.trim() });
      setMessage(result.message);
      if (result.resetToken) setToken(result.resetToken);
      setStep("reset");
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Could not start password reset.");
    } finally {
      setBusy(false);
    }
  }

  async function onReset(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setMessage(null);
    if (newPassword.length < 8) {
      setError("Password must be at least 8 characters.");
      return;
    }
    setBusy(true);
    try {
      const result = await api.authResetPassword({
        email: email.trim(),
        token: token.trim(),
        newPassword,
      });
      setMessage(result.message);
      setTimeout(() => router.replace("/login"), 1200);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Could not reset password.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthLayout headline="Reset your password">
      {step === "request" ? (
        <form onSubmit={onRequest} className="space-y-4">
          <p className="text-sm text-[#5c616b]">
            Enter the email on your account. A reset code is emailed when SMTP is configured;
            in local Development it is also written to the API console.
          </p>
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
          {error ? <p className="text-sm text-danger">{error}</p> : null}
          <button type="submit" disabled={busy} className={authPrimaryBtnClass}>
            {busy ? "Sending…" : "Send reset code"}
          </button>
        </form>
      ) : (
        <form onSubmit={onReset} className="space-y-4">
          {message ? <p className="text-sm text-[#5c616b]">{message}</p> : null}
          <label className="block">
            <span className="text-sm font-medium text-[#1d1f24]">Reset code</span>
            <input
              type="text"
              required
              value={token}
              onChange={(e) => setToken(e.target.value)}
              className={authFieldClass}
            />
          </label>
          <label className="block">
            <span className="text-sm font-medium text-[#1d1f24]">New password</span>
            <input
              type="password"
              autoComplete="new-password"
              required
              minLength={8}
              value={newPassword}
              onChange={(e) => setNewPassword(e.target.value)}
              className={authFieldClass}
            />
          </label>
          {error ? <p className="text-sm text-danger">{error}</p> : null}
          <button type="submit" disabled={busy} className={authPrimaryBtnClass}>
            {busy ? "Updating…" : "Update password"}
          </button>
          <button
            type="button"
            className="w-full text-sm text-[#5c616b] hover:text-accent"
            onClick={() => {
              setStep("request");
              setError(null);
              setMessage(null);
            }}
          >
            Use a different email
          </button>
        </form>
      )}

      <p className="mt-8 text-center text-sm text-[#5c616b]">
        Remembered it?{" "}
        <Link href="/login" className="font-medium text-accent underline-offset-2 hover:underline">
          Log in
        </Link>
      </p>
    </AuthLayout>
  );
}
