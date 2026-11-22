"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
} from "react";
import { api } from "@/lib/api";
import { AuthSession, loadSession, saveSession } from "@/lib/session";

type AuthUser = {
  id: string;
  email: string;
  displayName: string;
  phoneNumber?: string;
  subscriptionPlan?: string;
};

type RegisterInput = {
  email: string;
  password: string;
  phoneNumber: string;
  displayName?: string;
  subscriptionPlan?: string;
  paymentMethod: {
    cardNumber: string;
    expMonth: string;
    expYear: string;
    cvc: string;
    billingName: string;
  };
};

type AuthContextValue = {
  ready: boolean;
  user: AuthUser | null;
  token: string | null;
  login: (email: string, password: string) => Promise<void>;
  register: (input: RegisterInput) => Promise<void>;
  logout: () => void;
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
  };
}

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [ready, setReady] = useState(false);
  const [session, setSession] = useState<AuthSession | null>(null);

  useEffect(() => {
    setSession(loadSession());
    setReady(true);
  }, []);

  const applySession = useCallback((next: AuthSession | null) => {
    saveSession(next);
    setSession(next);
  }, []);

  const login = useCallback(
    async (email: string, password: string) => {
      const result = await api.authLogin({ email, password });
      applySession({
        token: result.token,
        email: result.email,
        displayName: result.displayName,
        userId: result.userId,
        phoneNumber: result.phoneNumber ?? undefined,
        subscriptionPlan: result.subscriptionPlan,
      });
    },
    [applySession],
  );

  const register = useCallback(
    async (input: RegisterInput) => {
      const result = await api.authRegister(input);
      applySession({
        token: result.token,
        email: result.email,
        displayName: result.displayName,
        userId: result.userId,
        phoneNumber: result.phoneNumber ?? undefined,
        subscriptionPlan: result.subscriptionPlan,
      });
    },
    [applySession],
  );

  const logout = useCallback(() => {
    applySession(null);
  }, [applySession]);

  const refreshMe = useCallback(async () => {
    const current = loadSession();
    if (!current?.token) {
      applySession(null);
      return;
    }
    try {
      const me = await api.authMe();
      applySession({
        token: current.token,
        email: me.email,
        displayName: me.displayName,
        userId: me.id,
        phoneNumber: me.phoneNumber ?? undefined,
        subscriptionPlan: me.subscriptionPlan,
      });
    } catch {
      applySession(null);
    }
  }, [applySession]);

  const value = useMemo<AuthContextValue>(
    () => ({
      ready,
      user: session ? sessionToUser(session) : null,
      token: session?.token ?? null,
      login,
      register,
      logout,
      refreshMe,
    }),
    [ready, session, login, register, logout, refreshMe],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used within AuthProvider");
  return ctx;
}
