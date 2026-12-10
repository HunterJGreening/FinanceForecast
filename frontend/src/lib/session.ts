const SESSION_KEY = "dfh.auth.profile";

export type AuthSession = {
  email: string;
  displayName: string;
  userId: string;
  phoneNumber?: string;
  subscriptionPlan?: string;
  mfaEnabled?: boolean;
};

export function loadSession(): AuthSession | null {
  if (typeof window === "undefined") return null;
  try {
    const raw = localStorage.getItem(SESSION_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as AuthSession;
    if (!parsed?.email || !parsed?.userId) return null;
    return parsed;
  } catch {
    return null;
  }
}

export function saveSession(session: AuthSession | null) {
  if (typeof window === "undefined") return;
  if (!session) {
    localStorage.removeItem(SESSION_KEY);
    // Clear legacy token session if present
    localStorage.removeItem("dfh.auth.session");
    return;
  }
  localStorage.setItem(SESSION_KEY, JSON.stringify(session));
  localStorage.removeItem("dfh.auth.session");
}
