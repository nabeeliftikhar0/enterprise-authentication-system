'use client';

import { useAuth } from '@/lib/auth-context';
import { ApiError } from '@/lib/api';
import Link from 'next/link';
import { useSearchParams } from 'next/navigation';
import { useState } from 'react';

export function VerifyEmailClient() {
  const auth = useAuth();
  const search = useSearchParams();

  const [userId, setUserId] = useState(search.get('userId') ?? '');
  const [token, setToken] = useState(search.get('token') ?? '');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [ok, setOk] = useState(false);

  async function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      await auth.verifyEmail(userId, token);
      setOk(true);
    } catch (err) {
      if (err instanceof ApiError) setError(`Verification failed (${err.status}).`);
      else setError('Verification failed.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <main style={{ maxWidth: 720, margin: '48px auto', padding: 16 }}>
      <h1 style={{ margin: 0 }}>Verify email</h1>
      <p style={{ color: '#374151' }}>
        After verification, you can <Link href="/login">login</Link>.
      </p>
      <form onSubmit={onSubmit} style={{ display: 'grid', gap: 12 }}>
        <label style={{ display: 'grid', gap: 6 }}>
          <span>User ID</span>
          <input
            value={userId}
            onChange={(e) => setUserId(e.target.value)}
            required
            style={{ padding: 10, borderRadius: 8, border: '1px solid #d1d5db' }}
          />
        </label>
        <label style={{ display: 'grid', gap: 6 }}>
          <span>Token</span>
          <textarea
            value={token}
            onChange={(e) => setToken(e.target.value)}
            required
            rows={6}
            style={{ padding: 10, borderRadius: 8, border: '1px solid #d1d5db' }}
          />
        </label>
        <button
          type="submit"
          disabled={busy}
          style={{
            padding: 10,
            borderRadius: 8,
            border: '1px solid #111827',
            background: busy ? '#9ca3af' : '#111827',
            color: 'white',
            cursor: busy ? 'not-allowed' : 'pointer',
          }}
        >
          {busy ? 'Verifying…' : 'Verify'}
        </button>
        {ok ? <p style={{ color: '#065f46' }}>Email verified.</p> : null}
        {error ? <p style={{ color: '#b91c1c' }}>{error}</p> : null}
      </form>
    </main>
  );
}

