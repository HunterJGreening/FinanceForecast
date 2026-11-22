"use client";

import Link from "next/link";
import { motion } from "framer-motion";
import { cn } from "@/lib/utils";

const plans = [
  {
    id: "starter",
    name: "Starter",
    price: "$29",
    period: "/month",
    blurb: "Solo operators building their first rolling cash view.",
    features: ["1 workspace", "Excel & CSV imports", "13-week forecast", "Email support"],
  },
  {
    id: "growth",
    name: "Growth",
    price: "$79",
    period: "/month",
    blurb: "More history, bank actuals, and sharper variance reviews.",
    features: ["Everything in Starter", "Bank imports", "Variance & snapshots", "Priority support"],
    featured: true,
  },
  {
    id: "scale",
    name: "Scale",
    price: "$149",
    period: "/month",
    blurb: "For teams that need Business Central and board-ready lineage.",
    features: ["Everything in Growth", "Business Central sync", "Audit trail", "Onboarding call"],
  },
];

export default function SubscriptionsPage() {
  return (
    <div className="bg-white">
      <section className="mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 sm:py-24">
        <motion.div
          initial={{ opacity: 0, y: 10 }}
          animate={{ opacity: 1, y: 0 }}
          transition={{ duration: 0.45 }}
        >
          <p className="font-display text-sm font-medium uppercase tracking-[0.14em] text-gold">
            Subscriptions
          </p>
          <h1 className="mt-3 max-w-2xl font-display text-4xl font-semibold tracking-tight text-accent sm:text-5xl">
            Simple plans. Your data stays yours.
          </h1>
          <p className="mt-4 max-w-xl text-base leading-relaxed text-muted sm:text-lg">
            Pick a plan when you create an account. Upgrade later from your profile as the
            workspace grows — no purple noise, just clear cash tools.
          </p>
        </motion.div>

        <div className="mt-14 grid gap-6 md:grid-cols-3">
          {plans.map((plan, i) => (
            <motion.div
              key={plan.id}
              initial={{ opacity: 0, y: 12 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: 0.4, delay: 0.08 + i * 0.06 }}
              className={cn(
                "flex flex-col border border-border bg-white p-6",
                plan.featured && "border-gold shadow-glow",
              )}
            >
              <p className="font-display text-lg font-semibold text-accent">{plan.name}</p>
              <p className="mt-4 font-display text-4xl font-semibold tracking-tight text-accent">
                {plan.price}
                <span className="text-base font-medium text-muted">{plan.period}</span>
              </p>
              <p className="mt-3 text-sm leading-relaxed text-muted">{plan.blurb}</p>
              <ul className="mt-6 flex-1 space-y-2.5">
                {plan.features.map((f) => (
                  <li key={f} className="border-l-2 border-gold/60 pl-3 text-sm text-foreground">
                    {f}
                  </li>
                ))}
              </ul>
              <Link
                href={`/register?plan=${plan.id}`}
                className={cn(
                  "mt-8 inline-flex min-h-11 items-center justify-center rounded-md px-4 text-sm font-semibold transition",
                  plan.featured
                    ? "bg-gold text-accent hover:brightness-95"
                    : "border border-border text-accent hover:border-gold/50 hover:bg-gold-soft",
                )}
              >
                Get started
              </Link>
            </motion.div>
          ))}
        </div>
      </section>
    </div>
  );
}
