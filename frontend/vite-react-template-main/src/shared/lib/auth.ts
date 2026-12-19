export const AUTH_TOKEN_STORAGE_KEY = 'token';
export const AUTH_TOKEN_CHANGED_EVENT = 'app-auth-token-changed';

const dispatchAuthChanged = () => {
  if (typeof window === 'undefined') {
    return;
  }

  window.dispatchEvent(new CustomEvent(AUTH_TOKEN_CHANGED_EVENT));
};

export const getStoredToken = () => {
  if (typeof window === 'undefined') {
    return null;
  }

  return localStorage.getItem(AUTH_TOKEN_STORAGE_KEY);
};

export const storeToken = (token: string) => {
  if (typeof window === 'undefined') {
    return;
  }

  localStorage.setItem(AUTH_TOKEN_STORAGE_KEY, token);
  dispatchAuthChanged();
};

export const clearStoredToken = () => {
  if (typeof window === 'undefined') {
    return;
  }

  localStorage.removeItem(AUTH_TOKEN_STORAGE_KEY);
  dispatchAuthChanged();
};

export const createAuthHeaders = (headers?: HeadersInit) => {
  const mergedHeaders = new Headers(headers ?? {});
  const token = getStoredToken();

  if (token && !mergedHeaders.has('Authorization')) {
    mergedHeaders.set('Authorization', `bearer ${token}`);
  }

  return mergedHeaders;
};

export const authFetch = async (input: RequestInfo | URL, init?: RequestInit) => {
  const response = await fetch(input, {
    ...init,
    headers: createAuthHeaders(init?.headers),
  });

  if (response.status === 401 || response.status === 403) {
    clearStoredToken();
  }

  return response;
};
const decodeTokenPayload = (token: string): Record<string, unknown> | null => {
  const part = token.split('.')[1];
  if (!part) {
    return null;
  }
  try {
    const base64 = part.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(part.length / 4) * 4, '=');
    const json = decodeURIComponent(
      Array.from(atob(base64), (char) => `%${char.charCodeAt(0).toString(16).padStart(2, '0')}`).join(''),
    );
    const payload = JSON.parse(json);
    return payload && typeof payload === 'object' ? (payload as Record<string, unknown>) : null;
  } catch {
    return null;
  }
};

/** Benutzername des angemeldeten Benutzers aus dem JWT (Claim `unique_name`), sonst null. */
export const getCurrentUserName = (): string | null => {
  const token = getStoredToken();
  if (!token) {
    return null;
  }
  const payload = decodeTokenPayload(token);
  const name =
    payload?.unique_name ??
    payload?.name ??
    payload?.['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name'];
  return typeof name === 'string' && name.trim() ? name.trim() : null;
};

/** true, wenn das gespeicherte Token zum gemeinsamen Demo-Konto gehört (Claim `demo`). */
export const isDemoSession = (token: string | null = getStoredToken()): boolean => {
  if (!token) {
    return false;
  }
  const value = decodeTokenPayload(token)?.demo;
  return value === 'true' || value === true;
};
