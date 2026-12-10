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
