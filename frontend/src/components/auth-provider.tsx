"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
} from "react";
import { api, AuthLoginResponse, AuthSessionPayload } from "@/lib/api";
import { AuthSession, loadSession, saveSession } from "@/lib/session";

type AuthUser = {
  id: string;
  email: string;
  displayName: string;
  phoneNumber?: string;
  subscriptionPlan?: string;
  mfaEnabled?: boolean;
};

type RegisterInput = {
  email: string;
  password: string;
  phoneNumber: string;
  displayName?: string;
  subscriptionPlan?: string;
};

type AuthContextValue = {
  ready: boolean;
  user: AuthUser | null;
  login: (email: string, password: string) => Promise<AuthLoginResponse>;
  completeMfa: (mfaToken: string, code: string) => Promise<void>;
  register: (input: RegisterInput) => Promise<{ message: string; requiresEmailConfirmation: boolean }>;
  logout: () => Promise<void>;
  refreshMe: () => Promise<void>;
};

const AuthContext = createContext<AuthContextValue | null>(null);

function sessionToUser(session: AuthSession): AuthUser {
  return {
    id: session.userId,
    email: session.email,
    displayName: session.displayName || session.email,
    phoneNumber: session.phoneNumber,
    subscriptionPlan: session.subscriptionPlan,
    mfaEnabled: session.mfaEnabled,
  };
}

function payloadToSession(payload: AuthSessionPayload): AuthSession {
  return {
    userId: payload.userId,
    email: payload.email,
    displayName: payload.displayName,
    phoneNumber: payload.phoneNumber ?? undefined,
    subscriptionPlan: payload.subscriptionPlan,
    mfaEnabled: payload.mfaEnabled,
  };
}

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [ready, setReady] = useState(false);
  const [session, setSession] = useState<AuthSession | null>(null);

  const applySession = useCallback((next: AuthSession | null) => {
    saveSession(next);
    setSession(next);
  }, []);

  const refreshMe = useCallback(async () => {
    try {
      const me = await api.authMe();
      applySession({
        userId: me.id,
        email: me.email,
        displayName: me.displayName,
        phoneNumber: me.phoneNumber ?? undefined,
        subscriptionPlan: me.subscriptionPlan,
        mfaEnabled: me.mfaEnabled,
      });
    } catch {
      try {
        const refreshed = await api.authRefresh();
        if (refreshed.session) {
          applySession(payloadToSession(refreshed.session));
          return;
        }
      } catch {
        /* fall through */
      }
      applySession(null);
    }
  }, [applySession]);

  useEffect(() => {
    const cached = loadSession();
    if (cached) setSession(cached);
    void (async () => {
      await refreshMe();
      setReady(true);
    })();
  }, [refreshMe]);

  const login = useCallback(
    async (email: string, password: string) => {
      const result = await api.authLogin({ email, password });
      if (result.session) applySession(payloadToSession(result.session));
      return result;
    },
    [applySession],
  );

  const completeMfa = useCallback(
    async (mfaToken: string, code: string) => {
      const result = await api.authMfaVerify({ mfaToken, code });
      if (!result.session) throw new Error("MFA verification failed.");
      applySession(payloadToSession(result.session));
    },
    [applySession],
  );

  const register = useCallback(async (input: RegisterInput) => {
    return api.authRegister(input);
  }, []);

  const logout = useCallback(async () => {
    try {
      await api.authLogout();
    } catch {
      /* still clear local */
    }
    applySession(null);
  }, [applySession]);

  const value = useMemo<AuthContextValue>(
    () => ({
      ready,
      user: session ? sessionToUser(session) : null,
      login,
      completeMfa,
      register,
      logout,
      refreshMe,
    }),
    [ready, session, login, completeMfa, register, logout, refreshMe],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used within AuthProvider");
  return ctx;
}
