"use client";

import Link from "next/link";
import { motion } from "framer-motion";

const topics = [
  {
    title: "Getting started",
    body: "Create an account, pick a plan, then import AR or AP from Excel or CSV. Map columns once, review open items, and run your first thirteen-week forecast.",
  },
  {
    title: "Imports & mapping",
    body: "If a file fails to load, check headers match your field map and that dates and amounts are plain values. Re-upload after fixing the sheet — your previous imports stay in place.",
  },
  {
    title: "Forecast numbers look off",
    body: "Open lineage on the figure first. Most surprises come from lines still pending review, an opening cash balance, or a recurring rule that needs an end date.",
  },
  {
    title: "Billing & plans",
    body: "Upgrade or change plan from your profile when you are signed in. Starter includes email support; Growth and Scale get priority replies.",
  },
  {
    title: "Account & access",
    body: "Forgot your password? Use the reset link on the login page. Each workspace is private to your account — we never mix demo data into a live signup.",
  },
  {
    title: "Something broken",
    body: "Tell us the page, what you expected, and what you saw. Screenshots help. We aim to reply within one business day on Starter, faster on priority plans.",
  },
];

export default function SupportPage() {
  return (
    <div className="bg-white">
      <section className="relative overflow-hidden">
        <div
          className="pointer-events-none absolute inset-0 opacity-[0.35]"
          aria-hidden
          style={{
            backgroundImage:
              "radial-gradient(ellipse 70% 45% at 15% 0%, rgba(199,166,94,0.2), transparent), linear-gradient(180deg, rgba(24,40,91,0.04), transparent 50%)",
          }}
        />
        <div className="relative mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 sm:py-24">
          <motion.p
            initial={{ opacity: 0, y: 8 }}
            animate={{ opacity: 1, y: 0 }}
            className="font-display text-sm font-medium uppercase tracking-[0.14em] text-gold"
          >
            Support
          </motion.p>
          <motion.h1
            initial={{ opacity: 0, y: 10 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ delay: 0.05 }}
            className="mt-3 max-w-3xl font-display text-4xl font-semibold tracking-tight text-accent sm:text-5xl"
          >
            Help when the forecast needs a human.
          </motion.h1>
          <motion.p
            initial={{ opacity: 0, y: 10 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ delay: 0.1 }}
            className="mt-6 max-w-2xl text-base leading-relaxed text-muted sm:text-lg"
          >
            Short answers for the usual snags — and a direct line when you need more than a
            doc. We keep support as calm as the product.
          </motion.p>
          <motion.div
            initial={{ opacity: 0, y: 10 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ delay: 0.16 }}
            className="mt-8"
          >
            <a
              href="mailto:support@dynamicforecasthub.com"
              className="inline-flex min-h-11 items-center justify-center rounded-md bg-gold px-5 text-sm font-semibold text-accent transition hover:brightness-95"
            >
              Email support
            </a>
          </motion.div>
        </div>
      </section>

      <section className="border-t border-border/70 bg-surface">
        <div className="mx-auto grid w-full max-w-6xl gap-8 px-4 py-16 sm:px-6 md:grid-cols-2 md:gap-10 md:py-24">
          {topics.map((item, i) => (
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
            Prefer to dig in yourself?
          </p>
          <div className="flex flex-wrap gap-3">
            <Link
              href="/#product"
              className="inline-flex min-h-11 items-center justify-center rounded-md border border-border bg-white px-5 text-sm font-medium text-accent transition hover:border-gold/50 hover:bg-gold-soft"
            >
              How it works
            </Link>
            <Link
              href="/subscriptions"
              className="inline-flex min-h-11 items-center justify-center rounded-md bg-gold px-5 text-sm font-semibold text-accent transition hover:brightness-95"
            >
              View plans
            </Link>
          </div>
        </div>
      </section>
    </div>
  );
}
