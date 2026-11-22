"use client";

import Link from "next/link";
import { motion } from "framer-motion";

const reasons = [
  {
    title: "Review before you forecast",
    body: "Most tools dump every invoice into a model. We start with AR and AP review so the plan reflects judgment, not noise.",
  },
  {
    title: "Lineage on every figure",
    body: "Open any cash number and see the invoice, rule, or adjustment behind it. Board questions get answers in one click.",
  },
  {
    title: "Your workspace is private",
    body: "Each account owns its imports and forecasts. No shared demo dataset after you sign up — your numbers stay yours.",
  },
  {
    title: "Calm by design",
    body: "Apple-clean layout, Space Indigo and Golden Bronze, no dashboard clutter. Built for operators who want clarity, not chrome.",
  },
  {
    title: "Thirteen weeks that move with you",
    body: "Opening cash, bank actuals, recurring lines, and adjustments in one rolling view — the same rhythm you already run.",
  },
  {
    title: "Solo-scale security habits",
    body: "Private GitHub, JWT accounts, parameterized queries, and Postgres backups so recovery is boring when something breaks.",
  },
];

export default function WhyUsPage() {
  return (
    <div className="bg-white">
      <section className="relative overflow-hidden">
        <div
          className="pointer-events-none absolute inset-0 opacity-[0.35]"
          aria-hidden
          style={{
            backgroundImage:
              "radial-gradient(ellipse 75% 50% at 80% -10%, rgba(199,166,94,0.22), transparent), linear-gradient(180deg, rgba(24,40,91,0.05), transparent 48%)",
          }}
        />
        <div className="relative mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 sm:py-24">
          <motion.p
            initial={{ opacity: 0, y: 8 }}
            animate={{ opacity: 1, y: 0 }}
            className="font-display text-sm font-medium uppercase tracking-[0.14em] text-gold"
          >
            Why use us
          </motion.p>
          <motion.h1
            initial={{ opacity: 0, y: 10 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ delay: 0.05 }}
            className="mt-3 max-w-3xl font-display text-4xl font-semibold tracking-tight text-accent sm:text-5xl"
          >
            Cash forecasting that earns trust before it earns a chart.
          </motion.h1>
          <motion.p
            initial={{ opacity: 0, y: 10 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ delay: 0.1 }}
            className="mt-6 max-w-2xl text-base leading-relaxed text-muted sm:text-lg"
          >
            Dynamic Forecast Hub is for people who already live in open items and
            weekly cash — and want a quieter system that respects that work.
          </motion.p>
        </div>
      </section>

      <section className="border-t border-border/70 bg-surface">
        <div className="mx-auto grid w-full max-w-6xl gap-8 px-4 py-16 sm:px-6 md:grid-cols-2 md:gap-10 md:py-24">
          {reasons.map((item, i) => (
            <motion.div
              key={item.title}
              initial={{ opacity: 0, y: 12 }}
              whileInView={{ opacity: 1, y: 0 }}
              viewport={{ once: true, margin: "-40px" }}
              transition={{ duration: 0.4, delay: i * 0.04 }}
              className="border-l-2 border-gold/70 pl-4"
            >
              <h2 className="font-display text-xl font-semibold tracking-tight text-accent">
                {item.title}
              </h2>
              <p className="mt-2 text-sm leading-relaxed text-muted sm:text-base">{item.body}</p>
            </motion.div>
          ))}
        </div>
      </section>

      <section className="border-t border-border/70 bg-white">
        <div className="mx-auto flex w-full max-w-6xl flex-col gap-6 px-4 py-14 sm:flex-row sm:items-center sm:justify-between sm:px-6">
          <p className="max-w-md font-display text-xl font-semibold tracking-tight text-accent">
            Ready when you are.
          </p>
          <div className="flex flex-wrap gap-3">
            <Link
              href="/subscriptions"
              className="inline-flex min-h-11 items-center justify-center rounded-md border border-border bg-white px-5 text-sm font-medium text-accent transition hover:border-gold/50 hover:bg-gold-soft"
            >
              View plans
            </Link>
            <Link
              href="/register"
              className="inline-flex min-h-11 items-center justify-center rounded-md bg-gold px-5 text-sm font-semibold text-accent transition hover:brightness-95"
            >
              Create account
            </Link>
          </div>
        </div>
      </section>
    </div>
  );
}
