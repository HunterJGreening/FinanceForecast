"use client";

import Link from "next/link";
import { FormEvent, Suspense, useEffect, useMemo, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { useAuth } from "@/components/auth-provider";
import {
  AuthLayout,
  AuthSocialButtons,
  authFieldClass,
  authPrimaryBtnClass,
} from "@/components/auth-layout";
import { ApiError } from "@/lib/api";
import { cn } from "@/lib/utils";
import { Eye, EyeOff } from "lucide-react";

const plans = [
  { id: "starter", label: "Starter", price: "$29/mo" },
  { id: "growth", label: "Growth", price: "$79/mo" },
  { id: "scale", label: "Scale", price: "$149/mo" },
];

function RegisterForm() {
  const { register, user, ready } = useAuth();
  const router = useRouter();
  const search = useSearchParams();
  const planFromQuery = search.get("plan") || "starter";

  const [displayName, setDisplayName] = useState("");
  const [email, setEmail] = useState("");
  const [phone, setPhone] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [remember, setRemember] = useState(true);
  const [plan, setPlan] = useState(
    plans.some((p) => p.id === planFromQuery) ? planFromQuery : "starter",
  );
  const [billingName, setBillingName] = useState("");
  const [cardNumber, setCardNumber] = useState("");
  const [expMonth, setExpMonth] = useState("");
  const [expYear, setExpYear] = useState("");
  const [cvc, setCvc] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (ready && user) router.replace("/dashboard");
  }, [ready, user, router]);

  useEffect(() => {
    if (plans.some((p) => p.id === planFromQuery)) setPlan(planFromQuery);
  }, [planFromQuery]);

  const passwordChecks = useMemo(
    () => [
      { ok: password.length >= 8, label: "8 characters" },
      { ok: /\d/.test(password), label: "1 number" },
      {
        ok: /[$!@%&*#^()_\-+=\[\]{};:'",.<>/?\\|`~]/.test(password),
        label: "1 special character e.g., $, !, @, %, &",
      },
      {
        ok: password.length > 0 && password === password.trim(),
        label: "No leading or trailing whitespace",
      },
    ],
    [password],
  );

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    if (!passwordChecks.every((c) => c.ok)) {
      setError("Password does not meet the requirements.");
      return;
    }
    if (!phone.trim()) {
      setError("Phone number is required.");
      return;
    }
    setBusy(true);
    try {
      void remember;
      await register({
        email: email.trim(),
        password,
        phoneNumber: phone.trim(),
        displayName: displayName.trim() || undefined,
        subscriptionPlan: plan,
        paymentMethod: {
          cardNumber: cardNumber.replace(/\s/g, ""),
          expMonth,
          expYear,
          cvc,
          billingName: billingName.trim(),
        },
      });
      router.replace("/dashboard");
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Could not create account.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthLayout headline="Build clarity into your cash forecast">
      <AuthSocialButtons />

      <form onSubmit={onSubmit} className="space-y-4">
        <label className="block">
          <span className="text-sm font-medium text-[#1d1f24]">Name</span>
          <input
            type="text"
            autoComplete="name"
            value={displayName}
            onChange={(e) => setDisplayName(e.target.value)}
            className={authFieldClass}
          />
        </label>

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
          <span className="text-sm font-medium text-[#1d1f24]">Phone</span>
          <input
            type="tel"
            autoComplete="tel"
            required
            value={phone}
            onChange={(e) => setPhone(e.target.value)}
            placeholder="+61 …"
            className={authFieldClass}
          />
        </label>

        <label className="block">
          <span className="text-sm font-medium text-[#1d1f24]">Password</span>
          <div className="relative">
            <input
              type={showPassword ? "text" : "password"}
              autoComplete="new-password"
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

        <div className="rounded-md border border-[#e6e7eb] bg-white px-3 py-3">
          <p className="text-xs font-medium text-[#5c616b]">
            Create a password that contains at least:
          </p>
          <ul className="mt-2 space-y-1.5">
            {passwordChecks.map((c) => (
              <li key={c.label} className="flex items-center gap-2 text-xs text-[#1d1f24]">
                <span
                  className={cn(
                    "inline-flex h-4 w-4 items-center justify-center rounded-full text-[10px]",
                    c.ok ? "bg-success text-white" : "bg-[#e8e9ed] text-[#8b909a]",
                  )}
                >
                  {c.ok ? "✓" : ""}
                </span>
                {c.label}
              </li>
            ))}
          </ul>
        </div>

        <label className="flex items-start gap-2.5 text-sm text-[#1d1f24]">
          <input
            type="checkbox"
            checked={remember}
            onChange={(e) => setRemember(e.target.checked)}
            className="mt-0.5 h-4 w-4 rounded border-[#cfd2d8] accent-accent"
          />
          <span>Save email and login method on this device</span>
        </label>

        <fieldset>
          <legend className="text-sm font-medium text-[#1d1f24]">Subscription</legend>
          <div className="mt-2 grid grid-cols-3 gap-2">
            {plans.map((p) => (
              <button
                key={p.id}
                type="button"
                onClick={() => setPlan(p.id)}
                className={cn(
                  "rounded-md border bg-white px-2 py-2.5 text-left transition",
                  plan === p.id
                    ? "border-accent shadow-[0_0_0_1px_rgba(24,40,91,0.25)]"
                    : "border-[#d5d7db] hover:border-[#aeb3bc]",
                )}
              >
                <span className="block text-sm font-semibold text-[#1d1f24]">{p.label}</span>
                <span className="block text-xs text-[#5c616b]">{p.price}</span>
              </button>
            ))}
          </div>
        </fieldset>

        <fieldset className="space-y-3 border-t border-[#e6e7eb] pt-4">
          <legend className="text-sm font-medium text-[#1d1f24]">Payment method</legend>
          <p className="text-xs text-[#5c616b]">
            Only brand, last four digits, and expiry are stored — never the full number or CVC.
          </p>
          <label className="block">
            <span className="text-sm font-medium text-[#1d1f24]">Name on card</span>
            <input
              type="text"
              autoComplete="cc-name"
              required
              value={billingName}
              onChange={(e) => setBillingName(e.target.value)}
              className={authFieldClass}
            />
          </label>
          <label className="block">
            <span className="text-sm font-medium text-[#1d1f24]">Card number</span>
            <input
              type="text"
              inputMode="numeric"
              autoComplete="cc-number"
              required
              value={cardNumber}
              onChange={(e) => setCardNumber(e.target.value)}
              placeholder="4242 4242 4242 4242"
              className={authFieldClass}
            />
          </label>
          <div className="grid grid-cols-3 gap-2">
            <label className="block">
              <span className="text-sm font-medium text-[#1d1f24]">MM</span>
              <input
                type="text"
                inputMode="numeric"
                autoComplete="cc-exp-month"
                required
                maxLength={2}
                value={expMonth}
                onChange={(e) => setExpMonth(e.target.value)}
                className={authFieldClass}
              />
            </label>
            <label className="block">
              <span className="text-sm font-medium text-[#1d1f24]">YY</span>
              <input
                type="text"
                inputMode="numeric"
                autoComplete="cc-exp-year"
                required
                maxLength={4}
                value={expYear}
                onChange={(e) => setExpYear(e.target.value)}
                className={authFieldClass}
              />
            </label>
            <label className="block">
              <span className="text-sm font-medium text-[#1d1f24]">CVC</span>
              <input
                type="password"
                inputMode="numeric"
                autoComplete="cc-csc"
                required
                maxLength={4}
                value={cvc}
                onChange={(e) => setCvc(e.target.value)}
                className={authFieldClass}
              />
            </label>
          </div>
        </fieldset>

        <p className="text-xs leading-relaxed text-[#5c616b]">
          By continuing, you agree to create a private forecast workspace for this account.
        </p>

        {error ? <p className="text-sm text-danger">{error}</p> : null}

        <button type="submit" disabled={busy} className={authPrimaryBtnClass}>
          {busy ? "Creating…" : "Sign up"}
        </button>
      </form>

      <p className="mt-8 text-center text-sm text-[#5c616b]">
        Already have an account?{" "}
        <Link href="/login" className="font-medium text-accent underline-offset-2 hover:underline">
          Log in
        </Link>
      </p>
    </AuthLayout>
  );
}

export default function RegisterPage() {
  return (
    <Suspense
      fallback={
        <div className="flex min-h-screen items-center justify-center bg-[#f7f7f8] text-sm text-muted">
          Loading…
        </div>
      }
    >
      <RegisterForm />
    </Suspense>
  );
}
