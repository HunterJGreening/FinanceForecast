const SESSION_KEY = "dfh.auth.session";

export type AuthSession = {
  token: string;
  email: string;
  displayName: string;
  userId: string;
  phoneNumber?: string;
  subscriptionPlan?: string;
};

export function loadSession(): AuthSession | null {
  if (typeof window === "undefined") return null;
  try {
    const raw = localStorage.getItem(SESSION_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as AuthSession;
    if (!parsed?.token || !parsed?.email) return null;
    return parsed;
  } catch {
    return null;
  }
}

export function saveSession(session: AuthSession | null) {
  if (typeof window === "undefined") return;
  if (!session) {
    localStorage.removeItem(SESSION_KEY);
    return;
  }
  localStorage.setItem(SESSION_KEY, JSON.stringify(session));
}

export function hasSession(): boolean {
  return loadSession() !== null;
}
