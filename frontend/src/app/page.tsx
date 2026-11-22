"use client";

import Link from "next/link";
import { motion } from "framer-motion";

export default function LandingPage() {
  return (
    <div className="bg-white">
      <section className="car-paint relative min-h-[calc(100dvh-4.5rem)]">
        <div className="car-paint-sheen" aria-hidden />
        <div className="relative z-[2] mx-auto flex min-h-[calc(100dvh-4.5rem)] w-full max-w-6xl flex-col justify-center px-4 pb-20 pt-16 sm:px-6 sm:pb-28 sm:pt-24">
          <motion.p
            initial={{ opacity: 0, y: 10 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ duration: 0.55 }}
            className="car-paint-brand font-display text-4xl font-semibold tracking-tight sm:text-6xl md:text-7xl"
          >
            Dynamic Forecast Hub
          </motion.p>
          <motion.h1
            initial={{ opacity: 0, y: 12 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ duration: 0.55, delay: 0.08 }}
            className="mt-6 max-w-2xl font-display text-2xl font-medium tracking-tight text-white/95 sm:text-3xl md:text-4xl"
          >
            Cash clarity from the invoices you already review.
          </motion.h1>
          <motion.p
            initial={{ opacity: 0, y: 12 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ duration: 0.55, delay: 0.16 }}
            className="mt-5 max-w-xl text-base leading-relaxed text-white/70 sm:text-lg"
          >
            Import AR and AP, accept what belongs in the plan, and see a thirteen-week
            cash forecast with lineage — quiet, precise, and yours alone.
          </motion.p>
          <motion.div
            initial={{ opacity: 0, y: 12 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ duration: 0.55, delay: 0.24 }}
            className="mt-10 flex flex-wrap items-center gap-3"
          >
            <Link
              href="/register"
              className="inline-flex min-h-11 items-center justify-center rounded-md bg-gold px-5 py-2.5 text-sm font-semibold text-accent transition hover:brightness-110"
            >
              Get started
            </Link>
            <Link
              href="/login"
              className="inline-flex min-h-11 items-center justify-center rounded-md border border-white/25 bg-white/5 px-5 py-2.5 text-sm font-medium text-white/90 backdrop-blur-sm transition hover:border-gold/50 hover:bg-white/10"
            >
              Log in
            </Link>
          </motion.div>
        </div>
      </section>

      <section id="product" className="border-t border-border/70 bg-surface">
        <div className="mx-auto grid w-full max-w-6xl gap-12 px-4 py-20 sm:px-6 md:grid-cols-2 md:gap-16 md:py-28">
          <div>
            <p className="font-display text-sm font-medium uppercase tracking-[0.14em] text-gold">
              How it works
            </p>
            <h2 className="mt-3 font-display text-3xl font-semibold tracking-tight text-accent sm:text-4xl">
              One workspace. Your data only.
            </h2>
            <p className="mt-4 max-w-md text-base leading-relaxed text-muted">
              Each account keeps its own imports, reviews, and forecasts. Upload Excel or CSV,
              map columns, run the engine — then plan cash with the same discipline you use
              on open items.
            </p>
          </div>
          <ul className="space-y-8">
            {[
              {
                title: "Review before you forecast",
                body: "Accept or flag AR and AP lines so the plan reflects judgment, not raw dumps.",
              },
              {
                title: "Rolling thirteen weeks",
                body: "Opening cash, actuals, recurring lines, and adjustments in one calm view.",
              },
              {
                title: "Evidence when you need it",
                body: "Open lineage from any figure back to the invoice or rule that created it.",
              },
            ].map((item, i) => (
              <motion.li
                key={item.title}
                initial={{ opacity: 0, y: 10 }}
                whileInView={{ opacity: 1, y: 0 }}
                viewport={{ once: true, margin: "-40px" }}
                transition={{ duration: 0.4, delay: i * 0.06 }}
                className="border-l-2 border-gold/70 pl-4"
              >
                <p className="font-display text-lg font-semibold text-accent">{item.title}</p>
                <p className="mt-1.5 text-sm leading-relaxed text-muted">{item.body}</p>
              </motion.li>
            ))}
          </ul>
        </div>
      </section>

      <footer className="border-t border-border/70 bg-white">
        <div className="mx-auto flex w-full max-w-6xl flex-col gap-3 px-4 py-10 sm:flex-row sm:items-center sm:justify-between sm:px-6">
          <p className="font-display text-sm font-semibold text-accent">Dynamic Forecast Hub</p>
          <div className="flex flex-wrap items-center gap-x-4 gap-y-2 text-sm text-muted">
            <p>Built for solo operators who want board-ready cash views.</p>
            <Link href="/support" className="font-medium text-accent transition hover:text-gold">
              Support
            </Link>
          </div>
        </div>
      </footer>
    </div>
  );
}
