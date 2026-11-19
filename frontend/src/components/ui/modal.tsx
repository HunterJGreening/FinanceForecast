"use client";

import { useEffect, useState } from "react";
import { createPortal } from "react-dom";
import { cn } from "@/lib/utils";

/** Full-screen overlay portaled to body so sticky nav never covers it. */
export function Modal({
  children,
  className,
  onBackdropClick,
}: {
  children: React.ReactNode;
  className?: string;
  onBackdropClick?: () => void;
}) {
  const [mounted, setMounted] = useState(false);

  useEffect(() => setMounted(true), []);

  useEffect(() => {
    if (!onBackdropClick) return;
    const close = onBackdropClick;
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") close();
    }
    document.addEventListener("keydown", onKey);
    const prev = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => {
      document.removeEventListener("keydown", onKey);
      document.body.style.overflow = prev;
    };
  }, [onBackdropClick]);

  if (!mounted) return null;

  return createPortal(
    <div
      role="presentation"
      className={cn(
        "fixed inset-0 z-[200] flex items-end justify-center bg-black/40 p-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] sm:items-center sm:p-4",
        className,
      )}
      onClick={onBackdropClick}
    >
      {children}
    </div>,
    document.body,
  );
}
