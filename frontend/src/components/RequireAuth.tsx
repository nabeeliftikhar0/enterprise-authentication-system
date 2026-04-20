'use client';

import { useAuth } from '@/lib/auth-context';
import { usePathname, useRouter } from 'next/navigation';
import { useEffect } from 'react';

export function RequireAuth({ children }: { children: React.ReactNode }) {
  const auth = useAuth();
  const router = useRouter();
  const pathname = usePathname();

  useEffect(() => {
    if (!auth.isReady) return;
    if (!auth.accessToken) router.replace(`/login?next=${encodeURIComponent(pathname)}`);
  }, [auth.isReady, auth.accessToken, pathname, router]);

  if (!auth.isReady) return <div style={{ padding: 16 }}>Loading…</div>;
  if (!auth.accessToken) return <div style={{ padding: 16 }}>Redirecting…</div>;
  return <>{children}</>;
}

