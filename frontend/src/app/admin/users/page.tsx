'use client';

import { RequireAuth } from '@/components/RequireAuth';
import { apiFetch, ApiError } from '@/lib/api';
import { useAuth } from '@/lib/auth-context';
import Link from 'next/link';
import { useEffect, useState } from 'react';

type UserSummary = { id: string; email: string | null; emailConfirmed: boolean };

export default function AdminUsersPage() {
  const auth = useAuth();
  const [items, setItems] = useState<UserSummary[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    (async () => {
      if (!auth.accessToken) return;
      setError(null);
      try {
        const data = await apiFetch<UserSummary[]>('/api/admin/users', {
          method: 'GET',
          accessToken: auth.accessToken,
        });
        setItems(data);
      } catch (e) {
        if (e instanceof ApiError) setError(`Request failed (${e.status}).`);
        else setError('Request failed.');
      }
    })();
  }, [auth.accessToken]);

  return (
    <RequireAuth>
      <main style={{ maxWidth: 860, margin: '48px auto', padding: 16 }}>
        <p style={{ margin: 0 }}>
          <Link href="/dashboard">← Back</Link>
        </p>
        <h1 style={{ marginTop: 12 }}>Admin: Users</h1>

        {error ? <p style={{ color: '#b91c1c' }}>{error}</p> : null}
        {!items && !error ? <p style={{ color: '#374151' }}>Loading…</p> : null}

        {items ? (
          <ul style={{ paddingLeft: 18 }}>
            {items.map((u) => (
              <li key={u.id}>
                <code>{u.id}</code> — {u.email ?? '(no email)'} {u.emailConfirmed ? '' : '(unverified)'}
              </li>
            ))}
          </ul>
        ) : null}
      </main>
    </RequireAuth>
  );
}

