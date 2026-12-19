import { API_BASE_URL } from '@/shared/config/appConfig';
import { authFetch, storeToken } from '@/shared/lib/auth';

export type AuthOptions = {
  selfSignup: boolean;
  accountRequests: boolean;
  demo: boolean;
};

/** Ohne Antwort vom Backend: keine Selbstregistrierung, kein Demo-Knopf. */
export const FALLBACK_AUTH_OPTIONS: AuthOptions = { selfSignup: false, accountRequests: true, demo: false };

const readDetail = async (response: Response, fallback: string) => {
  try {
    const body = await response.json();
    if (typeof body?.detail === 'string' && body.detail) return body.detail as string;
  } catch {
    /* kein JSON */
  }
  return fallback;
};

export const fetchAuthOptions = async (): Promise<AuthOptions> => {
  try {
    const response = await fetch(`${API_BASE_URL}/api/Auth/Options`);
    if (!response.ok) return FALLBACK_AUTH_OPTIONS;
    return { ...FALLBACK_AUTH_OPTIONS, ...(await response.json()) };
  } catch {
    return FALLBACK_AUTH_OPTIONS;
  }
};

export type AccountRequestInput = {
  name: string;
  email: string;
  company: string;
  phone: string;
  message: string;
  /** Honeypot, für Menschen unsichtbar. */
  website: string;
};

export const sendAccountRequest = async (input: AccountRequestInput) => {
  const response = await fetch(`${API_BASE_URL}/api/Auth/RequestAccount`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(input),
  });
  if (response.status === 429) {
    throw new Error('Zu viele Anfragen. Bitte später noch einmal versuchen.');
  }
  if (!response.ok) {
    throw new Error(await readDetail(response, 'Die Anfrage konnte nicht gesendet werden.'));
  }
};

/** Meldet im Demo-Konto an und speichert das Token. */
export const startDemo = async () => {
  const response = await fetch(`${API_BASE_URL}/api/Auth/Demo`, { method: 'POST' });
  if (response.status === 429) {
    throw new Error('Zu viele Anfragen. Bitte später noch einmal versuchen.');
  }
  if (!response.ok) {
    throw new Error(await readDetail(response, 'Der Demo-Zugang ist gerade nicht verfügbar.'));
  }
  const data = await response.json();
  if (!data?.token) {
    throw new Error('Der Demo-Zugang ist gerade nicht verfügbar.');
  }
  storeToken(data.token);
};

export type CurrentAccount = {
  id: number;
  username: string;
  email: string;
  isDemo: boolean;
  nextResetAt: string | null;
};

export const fetchCurrentAccount = async (): Promise<CurrentAccount | null> => {
  try {
    const response = await authFetch(`${API_BASE_URL}/api/Auth/Me`);
    return response.ok ? ((await response.json()) as CurrentAccount) : null;
  } catch {
    return null;
  }
};

export const changePassword = async (currentPassword: string, newPassword: string) => {
  const response = await authFetch(`${API_BASE_URL}/api/Auth/ChangePassword`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ currentPassword, newPassword }),
  });
  if (!response.ok) {
    throw new Error(await readDetail(response, 'Das Passwort konnte nicht geändert werden.'));
  }
};
