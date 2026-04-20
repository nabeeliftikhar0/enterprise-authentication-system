'use client';

import { useAuth } from '@/lib/auth-context';
import { ApiError } from '@/lib/api';
import Link from 'next/link';
import { useState } from 'react';

export default function RegisterPage() {
  const auth = useAuth();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<{ userId: string; verificationToken?: string | null } | null>(null);

  async function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      const r = await auth.register(email, password);
      setResult(r);
    } catch (err) {
      if (err instanceof ApiError) setError(`Register failed (${err.status}).`);
      else setError('Register failed.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <main style={{ maxWidth: 520, margin: '48px auto', padding: 16 }}>
      <h1 style={{ margin: 0 }}>Register</h1>
      <p style={{ color: '#374151' }}>
        Already have an account? <Link href="/login">Login</Link>
      </p>

      <form onSubmit={onSubmit} style={{ display: 'grid', gap: 12, maxWidth: 420 }}>
        <label style={{ display: 'grid', gap: 6 }}>
          <span>Email</span>
          <input
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            type="email"
            autoComplete="email"
            required
            style={{ padding: 10, borderRadius: 8, border: '1px solid #d1d5db' }}
          />
        </label>
        <label style={{ display: 'grid', gap: 6 }}>
          <span>Password (min 12 chars)</span>
          <input
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            type="password"
            autoComplete="new-password"
            required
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
          {busy ? 'Creating…' : 'Create account'}
        </button>
        {error ? <p style={{ color: '#b91c1c' }}>{error}</p> : null}
      </form>

      {result ? (
        <section style={{ marginTop: 24, padding: 12, border: '1px solid #d1d5db', borderRadius: 8 }}>
          <h2 style={{ margin: 0, fontSize: 16 }}>Verify your email</h2>
          <p style={{ marginTop: 8, color: '#374151' }}>
            In this demo, the backend uses a mock email sender. In Development it returns the verification token so you
            can test the flow.
          </p>
          <p style={{ marginTop: 8 }}>
            Go to{' '}
            <Link href={`/verify-email?userId=${encodeURIComponent(result.userId)}&token=${encodeURIComponent(result.verificationToken ?? '')}`}>
              verify email
            </Link>
          </p>
          {result.verificationToken ? (
            <pre style={{ marginTop: 12, padding: 12, background: '#111827', color: 'white', overflowX: 'auto' }}>
              {result.verificationToken}
            </pre>
          ) : null}
        </section>
      ) : null}
    </main>
  );
}

