/* eslint-disable react-hooks/exhaustive-deps */
'use client';

import React, { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { apiFetch } from './api';

type Me = {
  userId: string;
  email: string | null;
  roles: string[];
  permissions: string[];
};

type AuthState = {
  accessToken: string | null;
  me: Me | null;
  isReady: boolean;
  login(email: string, password: string): Promise<void>;
  register(email: string, password: string): Promise<{ userId: string; verificationToken?: string | null }>;
  verifyEmail(userId: string, token: string): Promise<void>;
  refresh(): Promise<void>;
  logout(): Promise<void>;
};

const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [accessToken, setAccessToken] = useState<string | null>(null);
  const [me, setMe] = useState<Me | null>(null);
  const [isReady, setIsReady] = useState(false);

  async function loadMe(token: string) {
    const data = await apiFetch<Me>('/api/auth/me', { method: 'GET', accessToken: token });
    setMe(data);
  }

  async function ensureCsrfCookie() {
    await apiFetch('/api/auth/csrf', { method: 'GET' });
  }

  async function login(email: string, password: string) {
    await ensureCsrfCookie();
    const resp = await apiFetch<{ accessToken: string }>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    });
    setAccessToken(resp.accessToken);
    await loadMe(resp.accessToken);
  }

  async function register(email: string, password: string) {
    await ensureCsrfCookie();
    const resp = await apiFetch<{ userId: string; email: string; verificationToken?: string | null }>(
      '/api/auth/register',
      { method: 'POST', body: JSON.stringify({ email, password }) },
    );
    return { userId: resp.userId, verificationToken: resp.verificationToken };
  }

  async function verifyEmail(userId: string, token: string) {
    await ensureCsrfCookie();
    await apiFetch('/api/auth/email/verify', {
      method: 'POST',
      body: JSON.stringify({ userId, token }),
    });
  }

  async function refresh() {
    await ensureCsrfCookie();
    const resp = await apiFetch<{ accessToken: string }>('/api/auth/refresh', { method: 'POST' });
    setAccessToken(resp.accessToken);
    await loadMe(resp.accessToken);
  }

  async function logout() {
    await ensureCsrfCookie();
    if (accessToken) {
      await apiFetch('/api/auth/logout', { method: 'POST', accessToken });
    } else {
      // Best-effort (server will still clear cookie if present)
      await apiFetch('/api/auth/logout', { method: 'POST' }).catch(() => undefined);
    }
    setAccessToken(null);
    setMe(null);
  }

  useEffect(() => {
    (async () => {
      try {
        await refresh();
      } catch {
        // Not logged in.
      } finally {
        setIsReady(true);
      }
    })();
  }, []);

  const value = useMemo<AuthState>(
    () => ({ accessToken, me, isReady, login, register, verifyEmail, refresh, logout }),
    [accessToken, me, isReady],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within AuthProvider');
  return ctx;
}

