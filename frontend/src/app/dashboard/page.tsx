'use client';

import { RequireAuth } from '@/components/RequireAuth';
import { useAuth } from '@/lib/auth-context';
import Link from 'next/link';

export default function DashboardPage() {
  const auth = useAuth();

  const isAdmin = (auth.me?.roles ?? []).some((r) => r.toLowerCase() === 'admin');
  const canReadUsers = (auth.me?.permissions ?? []).some((p) => p.toLowerCase() === 'users.read');

  return (
    <RequireAuth>
      <main style={{ maxWidth: 860, margin: '48px auto', padding: 16 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', gap: 12, alignItems: 'center' }}>
          <h1 style={{ margin: 0 }}>Dashboard</h1>
          <button
            onClick={() => auth.logout()}
            style={{
              padding: '8px 12px',
              borderRadius: 8,
              border: '1px solid #111827',
              background: 'white',
              cursor: 'pointer',
            }}
          >
            Logout
          </button>
        </div>

        <p style={{ marginTop: 12, color: '#374151' }}>Signed in as <b>{auth.me?.email ?? '(unknown)'}</b>.</p>

        <section style={{ marginTop: 20 }}>
          <h2 style={{ fontSize: 16 }}>Roles</h2>
          <pre style={{ padding: 12, borderRadius: 8, background: '#fff', border: '1px solid #e5e7eb' }}>
            {JSON.stringify(auth.me?.roles ?? [], null, 2)}
          </pre>
        </section>

        <section style={{ marginTop: 20 }}>
          <h2 style={{ fontSize: 16 }}>Permissions</h2>
          <pre style={{ padding: 12, borderRadius: 8, background: '#fff', border: '1px solid #e5e7eb' }}>
            {JSON.stringify(auth.me?.permissions ?? [], null, 2)}
          </pre>
        </section>

        <section style={{ marginTop: 20 }}>
          <h2 style={{ fontSize: 16 }}>Admin</h2>
          {isAdmin && canReadUsers ? (
            <Link href="/admin/users">View users</Link>
          ) : (
            <p style={{ color: '#374151' }}>
              Not authorized for admin users list (requires role <code>Admin</code> and permission <code>users.read</code>).
            </p>
          )}
        </section>
      </main>
    </RequireAuth>
  );
}

