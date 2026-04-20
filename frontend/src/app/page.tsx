export default function HomePage() {
  return (
    <main style={{ maxWidth: 860, margin: '48px auto', padding: 16 }}>
      <h1 style={{ margin: 0 }}>Enterprise Authentication System</h1>
      <p style={{ marginTop: 12, color: '#374151' }}>
        Secure auth demo (JWT access token + refresh rotation in HttpOnly cookie).
      </p>
      <p style={{ marginTop: 16 }}>
        <a href="/login">Login</a> · <a href="/register">Register</a> ·{' '}
        <a href="/dashboard">Dashboard</a>
      </p>
    </main>
  );
}

