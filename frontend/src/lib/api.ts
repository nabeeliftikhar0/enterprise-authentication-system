import { API_BASE_URL } from './config';
import { getXsrfToken } from './csrf';

export class ApiError extends Error {
  status: number;
  body: unknown;
  constructor(message: string, status: number, body: unknown) {
    super(message);
    this.status = status;
    this.body = body;
  }
}

export async function apiFetch<T>(
  path: string,
  init: RequestInit & { accessToken?: string } = {},
): Promise<T> {
  const url = `${API_BASE_URL}${path}`;
  const headers = new Headers(init.headers ?? {});

  headers.set('Content-Type', headers.get('Content-Type') ?? 'application/json');

  if (init.accessToken) headers.set('Authorization', `Bearer ${init.accessToken}`);

  const xsrf = getXsrfToken();
  if (xsrf) headers.set('X-XSRF-TOKEN', xsrf);

  const res = await fetch(url, {
    ...init,
    headers,
    credentials: 'include',
  });

  const text = await res.text();
  const body = text ? (safeJson(text) ?? text) : null;

  if (!res.ok) throw new ApiError(`API error ${res.status}`, res.status, body);
  return body as T;
}

function safeJson(s: string): unknown | null {
  try {
    return JSON.parse(s);
  } catch {
    return null;
  }
}

