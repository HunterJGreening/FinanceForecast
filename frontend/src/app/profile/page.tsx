"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import { PageHeader, Panel } from "@/components/ui/panel";
import { api, AuthMeResponse } from "@/lib/api";

export default function ProfilePage() {
  const { user, logout, ready, refreshMe } = useAuth();
  const router = useRouter();
  const [me, setMe] = useState<AuthMeResponse | null>(null);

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
  const payment = me?.paymentMethod;

  return (
    <div>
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
        </div>
        {payment?.last4 ? (
          <div>
            <p className="text-xs uppercase tracking-wide text-muted">Payment</p>
            <p className="mt-1 font-data text-sm text-foreground">
              {payment.brand ?? "Card"} ···· {payment.last4}
              {payment.expMonth && payment.expYear
                ? ` · ${String(payment.expMonth).padStart(2, "0")}/${payment.expYear}`
                : ""}
            </p>
            {payment.billingName ? (
              <p className="mt-0.5 text-xs text-muted">{payment.billingName}</p>
            ) : null}
          </div>
        ) : null}
        <Button
          variant="secondary"
          onClick={() => {
            logout();
            router.replace("/");
          }}
        >
          Sign out
        </Button>
      </Panel>
    </div>
  );
}
