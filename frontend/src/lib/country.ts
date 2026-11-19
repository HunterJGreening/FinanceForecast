/** Structured country visual indicators — not random colours. */
export type CountryBucket = "AU" | "NZ" | "US" | "EU" | "OTHER";

const EU = new Set([
  "EU",
  "EUR",
  "DE",
  "FR",
  "NL",
  "BE",
  "IT",
  "ES",
  "IE",
  "AT",
  "PT",
  "FI",
  "SE",
  "DK",
  "PL",
]);

export function countryBucket(code?: string | null): CountryBucket {
  if (!code) return "OTHER";
  const c = code.trim().toUpperCase();
  if (c === "AU" || c === "AUS" || c === "AUSTRALIA") return "AU";
  if (c === "NZ" || c === "NZL" || c === "NEW ZEALAND") return "NZ";
  if (c === "US" || c === "USA" || c === "UNITED STATES") return "US";
  if (EU.has(c) || c.includes("EUROPE")) return "EU";
  return "OTHER";
}

/** Tailwind-friendly class pairs for party name chips. */
export function countryChipClass(code?: string | null): string {
  switch (countryBucket(code)) {
    case "AU":
      return "bg-emerald-100 text-emerald-900 ring-1 ring-emerald-300";
    case "NZ":
      return "bg-sky-100 text-sky-900 ring-1 ring-sky-300";
    case "US":
      return "bg-amber-100 text-amber-950 ring-1 ring-amber-300";
    case "EU":
      return "bg-indigo-100 text-indigo-950 ring-1 ring-indigo-300";
    default:
      return "bg-stone-100 text-stone-800 ring-1 ring-stone-300";
  }
}

export function countryLabel(code?: string | null): string {
  switch (countryBucket(code)) {
    case "AU":
      return "Australia";
    case "NZ":
      return "New Zealand";
    case "US":
      return "United States";
    case "EU":
      return "Europe";
    default:
      return code?.trim() || "Other";
  }
}
