import { Suspense } from 'react';
import { VerifyEmailClient } from './VerifyEmailClient';

export default function VerifyEmailPage() {
  return (
    <Suspense fallback={<div style={{ padding: 16 }}>Loading…</div>}>
      <VerifyEmailClient />
    </Suspense>
  );
}

