import type { BankRuleDto, BankTransactionDto } from "@/lib/api";

const STOPWORDS = new Set(
  [
    "the",
    "and",
    "for",
    "from",
    "with",
    "payment",
    "transfer",
    "bank",
    "card",
    "visa",
    "amex",
    "debit",
    "credit",
    "purchase",
    "pos",
    "eftpos",
    "ref",
    "reference",
    "australia",
    "sydney",
    "melbourne",
    "brisbane",
    "perth",
    "transaction",
    "direct",
    "entry",
    "online",
    "mobile",
    "banking",
    "salary",
  ].map((s) => s.toLowerCase()),
);

const LARGE_AMOUNT = 500;

export type RuleSuggestion = {
  keyword: string;
  lineItemKey: string;
  matchCount: number;
  totalAbsAmount: number;
  sampleDescription: string;
};

function isDefaulted(tx: BankTransactionDto): boolean {
  if (!tx.matchedByRule) return true;
  return /defaulted/i.test(tx.flags ?? "");
}

/** Significant tokens from a bank narrative for keyword rules. */
export function extractTokens(description: string): string[] {
  const raw = description
    .toUpperCase()
    .replace(/[^A-Z0-9\s/-]/g, " ")
    .split(/[\s/-]+/)
    .map((t) => t.trim())
    .filter(Boolean);

  const out: string[] = [];
  for (const token of raw) {
    if (token.length < 4) continue;
    if (/^\d+$/.test(token)) continue;
    if (STOPWORDS.has(token.toLowerCase())) continue;
    out.push(token);
  }
  return out;
}

function coveredByExistingRule(token: string, rules: BankRuleDto[]): boolean {
  const upper = token.toUpperCase();
  return rules.some((r) => {
    const kw = r.keyword.trim().toUpperCase();
    if (!kw) return false;
    return upper.includes(kw) || kw.includes(upper);
  });
}

function defaultCategoryForSign(netAmount: number): string {
  return netAmount >= 0 ? "customer_receipts" : "other_payments";
}

/**
 * Suggest keyword → category rules from unmatched / defaulted bank lines.
 */
export function suggestBankRules(
  rows: BankTransactionDto[],
  rules: BankRuleDto[],
): RuleSuggestion[] {
  const candidates = rows.filter(isDefaulted);
  type Acc = {
    count: number;
    signedSum: number;
    absSum: number;
    sample: string;
  };
  const byToken = new Map<string, Acc>();

  for (const tx of candidates) {
    const tokens = extractTokens(tx.description);
    const seenInRow = new Set<string>();
    for (const token of tokens) {
      if (seenInRow.has(token)) continue;
      seenInRow.add(token);
      if (coveredByExistingRule(token, rules)) continue;

      const cur = byToken.get(token) ?? {
        count: 0,
        signedSum: 0,
        absSum: 0,
        sample: tx.description,
      };
      cur.count += 1;
      cur.signedSum += tx.amount;
      cur.absSum += Math.abs(tx.amount);
      byToken.set(token, cur);
    }
  }

  const suggestions: RuleSuggestion[] = [];
  for (const [keyword, acc] of byToken) {
    if (acc.count < 2 && acc.absSum < LARGE_AMOUNT) continue;
    suggestions.push({
      keyword,
      lineItemKey: defaultCategoryForSign(acc.signedSum),
      matchCount: acc.count,
      totalAbsAmount: Math.round(acc.absSum * 100) / 100,
      sampleDescription: acc.sample,
    });
  }

  return suggestions
    .sort((a, b) => b.matchCount - a.matchCount || b.totalAbsAmount - a.totalAbsAmount)
    .slice(0, 25);
}
