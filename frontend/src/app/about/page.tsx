"use client";

import Link from "next/link";
import { motion } from "framer-motion";

export default function AboutPage() {
  return (
    <div className="bg-white">
      <section className="relative overflow-hidden">
        <div
          className="pointer-events-none absolute inset-0 opacity-[0.35]"
          aria-hidden
          style={{
            backgroundImage:
              "radial-gradient(ellipse 70% 45% at 20% 0%, rgba(199,166,94,0.2), transparent), linear-gradient(180deg, rgba(24,40,91,0.04), transparent 50%)",
          }}
        />
        <div className="relative mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 sm:py-24">
          <motion.p
            initial={{ opacity: 0, y: 8 }}
            animate={{ opacity: 1, y: 0 }}
            className="font-display text-sm font-medium uppercase tracking-[0.14em] text-gold"
          >
            About us
          </motion.p>
          <motion.h1
            initial={{ opacity: 0, y: 10 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ delay: 0.05 }}
            className="mt-3 max-w-3xl font-display text-4xl font-semibold tracking-tight text-accent sm:text-5xl"
          >
            Built for people who live in the cash forecast.
          </motion.h1>
          <motion.p
            initial={{ opacity: 0, y: 10 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ delay: 0.1 }}
            className="mt-6 max-w-2xl text-base leading-relaxed text-muted sm:text-lg"
          >
            Dynamic Forecast Hub exists to turn AR and AP review into a calm thirteen-week
            plan — with lineage you can trust and a workspace that belongs only to you.
            We keep the product plain on purpose: fewer dashboards, more decisions.
          </motion.p>
        </div>
      </section>

      <section className="border-t border-border/70 bg-surface">
        <div className="mx-auto grid w-full max-w-6xl gap-12 px-4 py-16 sm:px-6 md:grid-cols-2 md:py-24">
          <div>
            <h2 className="font-display text-2xl font-semibold tracking-tight text-accent">
              What we believe
            </h2>
            <ul className="mt-6 space-y-5">
              {[
                {
                  title: "Judgment before math",
                  body: "Accept or flag open items first. The forecast should reflect how you actually run the business.",
                },
                {
                  title: "Evidence, not black boxes",
                  body: "Every figure should open back to an invoice, rule, or adjustment — quiet accountability.",
                },
                {
                  title: "Your data stays isolated",
                  body: "Each account owns its imports and forecasts. No shared demo soup after you sign up.",
                },
              ].map((item) => (
                <li key={item.title} className="border-l-2 border-gold/70 pl-4">
                  <p className="font-display text-lg font-semibold text-accent">{item.title}</p>
                  <p className="mt-1.5 text-sm leading-relaxed text-muted">{item.body}</p>
                </li>
              ))}
            </ul>
          </div>
          <div className="flex flex-col justify-between gap-8">
            <div>
              <h2 className="font-display text-2xl font-semibold tracking-tight text-accent">
                How we work
              </h2>
              <p className="mt-4 text-sm leading-relaxed text-muted sm:text-base">
                We are a focused product team shipping for solo finance operators and small
                companies who outgrew spreadsheets but do not want enterprise clutter. Design
                stays Apple-clean; colour stays true to Space Indigo and Golden Bronze.
              </p>
            </div>
            <div className="flex flex-wrap gap-3">
              <Link
                href="/subscriptions"
                className="inline-flex min-h-11 items-center justify-center rounded-md border border-border bg-white px-5 text-sm font-medium text-accent transition hover:border-gold/50 hover:bg-gold-soft"
              >
                View subscriptions
              </Link>
              <Link
                href="/register"
                className="inline-flex min-h-11 items-center justify-center rounded-md bg-gold px-5 text-sm font-semibold text-accent transition hover:brightness-95"
              >
                Create account
              </Link>
            </div>
          </div>
        </div>
      </section>
    </div>
  );
}
