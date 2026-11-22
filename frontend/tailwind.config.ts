import type { Config } from "tailwindcss";

export default {
  content: [
    "./src/pages/**/*.{js,ts,jsx,tsx,mdx}",
    "./src/components/**/*.{js,ts,jsx,tsx,mdx}",
    "./src/app/**/*.{js,ts,jsx,tsx,mdx}",
  ],
  theme: {
    extend: {
      colors: {
        background: "var(--background)",
        foreground: "var(--foreground)",
        surface: "var(--surface)",
        "surface-2": "var(--surface-2)",
        border: "var(--border)",
        muted: "var(--muted)",
        accent: "var(--accent)",
        "accent-soft": "var(--accent-soft)",
        gold: "var(--gold)",
        "gold-soft": "var(--gold-soft)",
        success: "var(--success)",
        warning: "var(--warning)",
        danger: "var(--danger)",
      },
      fontFamily: {
        sans: ["Outfit", "system-ui", "sans-serif"],
        display: ["Satoshi", "Outfit", "system-ui", "sans-serif"],
        data: ["IBM Plex Sans", "Outfit", "system-ui", "sans-serif"],
        mono: ["IBM Plex Sans", "ui-monospace", "monospace"],
      },
      boxShadow: {
        panel:
          "0 1px 0 rgba(24, 40, 91, 0.04), 0 10px 28px rgba(24, 40, 91, 0.07), 0 0 0 1px rgba(199, 166, 94, 0.04)",
        glow: "0 0 0 1px rgba(199, 166, 94, 0.28), 0 8px 24px rgba(24, 40, 91, 0.1)",
      },
      keyframes: {
        "fade-up": {
          "0%": { opacity: "0", transform: "translateY(8px)" },
          "100%": { opacity: "1", transform: "translateY(0)" },
        },
        "chart-in": {
          "0%": { opacity: "0", transform: "scaleY(0.96)" },
          "100%": { opacity: "1", transform: "scaleY(1)" },
        },
        shimmer: {
          "0%": { backgroundPosition: "0% 50%" },
          "100%": { backgroundPosition: "100% 50%" },
        },
      },
      animation: {
        "fade-up": "fade-up 0.45s ease-out both",
        "chart-in": "chart-in 0.55s ease-out both",
        shimmer: "shimmer 8s ease-in-out infinite alternate",
      },
    },
  },
  plugins: [],
} satisfies Config;
