"use client";

import { FormEvent, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import { PageHeader, Panel } from "@/components/ui/panel";
import { api, ApiError, AuthMeResponse } from "@/lib/api";

export default function ProfilePage() {
  const { user, logout, ready, refreshMe } = useAuth();
  const router = useRouter();
  const [me, setMe] = useState<AuthMeResponse | null>(null);
  const [mfaUri, setMfaUri] = useState<string | null>(null);
  const [mfaKey, setMfaKey] = useState<string | null>(null);
  const [mfaCode, setMfaCode] = useState("");
  const [disablePassword, setDisablePassword] = useState("");
  const [disableCode, setDisableCode] = useState("");
  const [recoveryCodes, setRecoveryCodes] = useState<string[] | null>(null);
  const [msg, setMsg] = useState<string | null>(null);
  const [err, setErr] = useState<string | null>(null);

  useEffect(() => {
    if (ready && !user) router.replace("/login");
  }, [ready, user, router]);

  useEffect(() => {
    if (!user) return;
    void api
      .authMe()
      .then(setMe)
      .catch(() => setMe(null));
    void refreshMe();
  }, [user, refreshMe]);

  if (!ready || !user) {
    return <p className="text-sm text-muted">Loading…</p>;
  }

  const plan = me?.subscriptionPlan ?? user.subscriptionPlan ?? "—";
  const phone = me?.phoneNumber ?? user.phoneNumber ?? "—";
  const mfaOn = me?.mfaEnabled ?? user.mfaEnabled ?? false;

  async function setupMfa() {
    setErr(null);
    setMsg(null);
    try {
      const setup = await api.authMfaSetup();
      setMfaUri(setup.authenticatorUri);
      setMfaKey(setup.sharedKey);
    } catch (e) {
      setErr(e instanceof ApiError ? e.message : "Could not start MFA setup.");
    }
  }

  async function enableMfa(e: FormEvent) {
    e.preventDefault();
    setErr(null);
    setMsg(null);
    try {
      const result = await api.authMfaEnable({ code: mfaCode.trim() });
      setRecoveryCodes(result.recoveryCodes);
      setMsg("MFA enabled. Store recovery codes somewhere safe.");
      setMfaCode("");
      const next = await api.authMe();
      setMe(next);
      await refreshMe();
    } catch (e) {
      setErr(e instanceof ApiError ? e.message : "Could not enable MFA.");
    }
  }

  async function disableMfa(e: FormEvent) {
    e.preventDefault();
    setErr(null);
    setMsg(null);
    try {
      await api.authMfaDisable({
        password: disablePassword,
        code: disableCode.trim(),
      });
      setMsg("MFA disabled.");
      setDisablePassword("");
      setDisableCode("");
      setMfaUri(null);
      setMfaKey(null);
      setRecoveryCodes(null);
      const next = await api.authMe();
      setMe(next);
      await refreshMe();
    } catch (e) {
      setErr(e instanceof ApiError ? e.message : "Could not disable MFA.");
    }
  }

  return (
    <div className="space-y-6">
      <PageHeader
        title="Profile"
        description="Account details for your private forecast workspace."
      />
      <Panel className="max-w-lg space-y-4 p-5">
        <div>
          <p className="text-xs uppercase tracking-wide text-muted">Name</p>
          <p className="mt-1 font-display text-lg font-semibold text-accent">{user.displayName}</p>
        </div>
        <div>
          <p className="text-xs uppercase tracking-wide text-muted">Email</p>
          <p className="mt-1 font-data text-sm text-foreground">{user.email}</p>
        </div>
        <div>
          <p className="text-xs uppercase tracking-wide text-muted">Phone</p>
          <p className="mt-1 font-data text-sm text-foreground">{phone}</p>
        </div>
        <div>
          <p className="text-xs uppercase tracking-wide text-muted">Subscription</p>
          <p className="mt-1 font-display text-sm font-semibold capitalize text-accent">{plan}</p>
          <p className="mt-1 text-xs text-muted">Billing via Stripe is planned; no card is stored yet.</p>
        </div>
        <Button
          variant="secondary"
          onClick={() => {
            void logout().then(() => router.replace("/"));
          }}
        >
          Sign out
        </Button>
      </Panel>

      <Panel className="max-w-lg space-y-4 p-5">
        <h2 className="font-display text-lg font-semibold text-accent">Security — MFA</h2>
        <p className="text-sm text-muted">
          Status: {mfaOn ? "Enabled" : "Disabled"}. Use an authenticator app (TOTP).
        </p>
        {err ? <p className="text-sm text-danger">{err}</p> : null}
        {msg ? <p className="text-sm text-success">{msg}</p> : null}
        {recoveryCodes ? (
          <div className="rounded border border-border bg-white p-3">
            <p className="text-xs font-medium text-muted">Recovery codes (shown once)</p>
            <ul className="mt-2 font-data text-xs">
              {recoveryCodes.map((c) => (
                <li key={c}>{c}</li>
              ))}
            </ul>
          </div>
        ) : null}

        {!mfaOn ? (
          <div className="space-y-3">
            <Button type="button" variant="secondary" onClick={() => void setupMfa()}>
              Set up authenticator
            </Button>
            {mfaKey ? (
              <div className="space-y-2 text-sm">
                <p className="break-all text-xs text-muted">Secret: {mfaKey}</p>
                {mfaUri ? (
                  <p className="break-all text-xs text-muted">otpauth: {mfaUri}</p>
                ) : null}
                <form onSubmit={enableMfa} className="flex flex-col gap-2">
                  <input
                    className="rounded border border-border px-3 py-2 text-sm"
                    value={mfaCode}
                    onChange={(e) => setMfaCode(e.target.value)}
                    placeholder="6-digit code"
                    required
                  />
                  <Button type="submit">Enable MFA</Button>
                </form>
              </div>
            ) : null}
          </div>
        ) : (
          <form onSubmit={disableMfa} className="space-y-2">
            <input
              type="password"
              className="w-full rounded border border-border px-3 py-2 text-sm"
              value={disablePassword}
              onChange={(e) => setDisablePassword(e.target.value)}
              placeholder="Current password"
              required
            />
            <input
              className="w-full rounded border border-border px-3 py-2 text-sm"
              value={disableCode}
              onChange={(e) => setDisableCode(e.target.value)}
              placeholder="Authenticator or recovery code"
              required
            />
            <Button type="submit" variant="secondary">
              Disable MFA
            </Button>
          </form>
        )}
      </Panel>
    </div>
  );
}
