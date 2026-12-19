import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { renderWithRouter, screen, waitFor } from '@/test/test-utils';
import LoginPage from '../LoginPage';
import SignupPage from '../SignupPage';
import RequestAccountPage from '../RequestAccountPage';
import { resetAuthOptionsCache } from '../../useAuthOptions';

const navigateMock = vi.fn();

vi.mock('react-router-dom', async () => {
  const actual = await vi.importActual<typeof import('react-router-dom')>('react-router-dom');
  return {
    ...actual,
    useNavigate: () => navigateMock,
  };
});

const createJsonResponse = (data: unknown, ok = true, status = 200) =>
  new Response(JSON.stringify(data), {
    status,
    headers: { 'Content-Type': 'application/json' },
    statusText: ok ? 'OK' : 'Bad Request',
  });

const DEMO_TOKEN =
  // Header.Payload.Signatur, Payload: {"unique_name":"demo","demo":"true"}
  'eyJhbGciOiJIUzUxMiJ9.' + btoa(JSON.stringify({ unique_name: 'demo', demo: 'true' })).replace(/=+$/, '') + '.sig';

/** Antwortet je nach Pfad; /api/Auth/Options lädt die Login-Seite immer zuerst. */
const routeFetch = (
  fetchMock: ReturnType<typeof vi.spyOn>,
  routes: Record<string, () => Response>,
  options = { selfSignup: false, accountRequests: true, demo: true },
) =>
  fetchMock.mockImplementation(async (input: RequestInfo | URL) => {
    const url = String(input);
    if (url.includes('/api/Auth/Options')) return createJsonResponse(options);
    const match = Object.keys(routes).find((key) => url.includes(key));
    if (!match) throw new Error(`Unerwarteter Aufruf: ${url}`);
    return routes[match]();
  });

beforeEach(() => resetAuthOptionsCache());

describe('LoginPage', () => {
  const fetchMock = vi.spyOn(global, 'fetch');

  beforeEach(() => {
    fetchMock.mockReset();
    localStorage.clear();
    navigateMock.mockReset();
  });

  afterEach(() => {
    fetchMock.mockReset();
  });

  it('submits credentials, stores the returned token, and navigates to green areas', async () => {
    routeFetch(fetchMock, { '/api/Auth/Login': () => createJsonResponse({ token: 'jwt-123' }) });

    renderWithRouter(<LoginPage />, { route: '/login', path: '/login' });

    await userEvent.type(screen.getByLabelText(/e-mail-adresse/i), 'user@example.com');
    await userEvent.type(screen.getByLabelText(/benutzername/i), 'demo');
    await userEvent.type(screen.getByLabelText(/passwort/i), 'password');
    await userEvent.click(screen.getByRole('button', { name: /einloggen/i }));
    await waitFor(() => expect(fetchMock).toHaveBeenCalled());
    expect(fetchMock).toHaveBeenCalledWith(
      expect.stringContaining('/api/Auth/Login'),
      expect.objectContaining({
        method: 'POST',
        headers: expect.objectContaining({ 'Content-Type': 'application/json' }),
      })
    );
    expect(localStorage.getItem('token')).toBe('jwt-123');
    expect(navigateMock).toHaveBeenCalledWith('/green-areas', { replace: true });
  });

  it('surfaces errors returned by the API', async () => {
    routeFetch(fetchMock, { '/api/Auth/Login': () => createJsonResponse({}, false, 401) });

    renderWithRouter(<LoginPage />, { route: '/login', path: '/login' });

    await userEvent.type(screen.getByLabelText(/e-mail-adresse/i), 'user@example.com');
    await userEvent.type(screen.getByLabelText(/benutzername/i), 'demo');
    await userEvent.type(screen.getByLabelText(/passwort/i), 'bad' );
    await userEvent.click(screen.getByRole('button', { name: /einloggen/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/login fehlgeschlagen/i);
    expect(localStorage.getItem('token')).toBeNull();
  });

  it('offers the demo and an account request instead of signing up', async () => {
    routeFetch(fetchMock, { '/api/Auth/Demo': () => createJsonResponse({ token: DEMO_TOKEN, nextResetAt: null }) });

    renderWithRouter(<LoginPage />, { route: '/login', path: '/login' });

    expect(screen.getByRole('link', { name: /konto anfragen/i })).toHaveAttribute('href', '/request-access');
    await userEvent.click(await screen.findByRole('button', { name: /demo ausprobieren/i }));

    await waitFor(() => expect(localStorage.getItem('token')).toBe(DEMO_TOKEN));
    expect(fetchMock).toHaveBeenCalledWith(expect.stringContaining('/api/Auth/Demo'), expect.objectContaining({ method: 'POST' }));
    expect(navigateMock).toHaveBeenCalledWith('/', { replace: true });
  });

  it('hides the demo button when the backend does not offer it', async () => {
    routeFetch(fetchMock, {}, { selfSignup: false, accountRequests: true, demo: false });

    renderWithRouter(<LoginPage />, { route: '/login', path: '/login' });

    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith(expect.stringContaining('/api/Auth/Options')));
    expect(screen.queryByRole('button', { name: /demo ausprobieren/i })).not.toBeInTheDocument();
  });
});

describe('RequestAccountPage', () => {
  const fetchMock = vi.spyOn(global, 'fetch');

  beforeEach(() => {
    fetchMock.mockReset();
    localStorage.clear();
  });

  it('sends the request and confirms it', async () => {
    routeFetch(fetchMock, { '/api/Auth/RequestAccount': () => createJsonResponse({ received: true }, true, 202) });

    renderWithRouter(<RequestAccountPage />, { route: '/request-access', path: '/request-access' });

    await userEvent.type(screen.getByLabelText(/^name/i), 'Erika Muster');
    await userEvent.type(screen.getByLabelText(/e-mail-adresse/i), 'erika@example.com');
    await userEvent.type(screen.getByLabelText(/firma/i), 'Baumpflege Muster');
    await userEvent.click(screen.getByRole('button', { name: /anfrage senden/i }));

    expect(await screen.findByText(/anfrage ist angekommen/i)).toBeInTheDocument();
    expect(screen.getByText(/erika@example.com/)).toBeInTheDocument();
    const call = fetchMock.mock.calls.find(([url]) => String(url).includes('/api/Auth/RequestAccount'));
    expect(JSON.parse(String(call?.[1]?.body))).toMatchObject({ name: 'Erika Muster', email: 'erika@example.com', company: 'Baumpflege Muster', website: '' });
  });

  it('requires name and email before sending', async () => {
    routeFetch(fetchMock, {});

    renderWithRouter(<RequestAccountPage />, { route: '/request-access', path: '/request-access' });
    await userEvent.click(screen.getByRole('button', { name: /anfrage senden/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/name und e-mail/i);
    expect(fetchMock.mock.calls.some(([url]) => String(url).includes('/api/Auth/RequestAccount'))).toBe(false);
  });

  it('shows the error message from the backend', async () => {
    routeFetch(fetchMock, {
      '/api/Auth/RequestAccount': () => createJsonResponse({ detail: 'Bitte eine gültige E-Mail-Adresse angeben.' }, false, 400),
    });

    renderWithRouter(<RequestAccountPage />, { route: '/request-access', path: '/request-access' });
    await userEvent.type(screen.getByLabelText(/^name/i), 'Erika');
    await userEvent.type(screen.getByLabelText(/e-mail-adresse/i), 'erika@x');
    await userEvent.click(screen.getByRole('button', { name: /anfrage senden/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/gültige e-mail-adresse/i);
  });
});

describe('SignupPage', () => {
  const fetchMock = vi.spyOn(global, 'fetch');

  beforeEach(() => {
    fetchMock.mockReset();
    localStorage.clear();
    navigateMock.mockReset();
  });

  afterEach(() => {
    fetchMock.mockReset();
  });

  it('creates an account, stores the token, and navigates to green areas when provided', async () => {
    fetchMock.mockResolvedValueOnce(createJsonResponse({ token: 'signup-token' }));

    renderWithRouter(<SignupPage />, { route: '/signup', path: '/signup' });

    await userEvent.type(screen.getByLabelText(/benutzername/i), 'demo');
    await userEvent.type(screen.getByLabelText(/^e-mail-adresse/i), 'demo@example.com');
    await userEvent.type(screen.getByLabelText(/^passwort$/i), 'password');
    await userEvent.type(screen.getByLabelText(/passwort bestätigen/i), 'password');
    await userEvent.click(screen.getByRole('button', { name: /konto erstellen/i }));

    await waitFor(() => expect(fetchMock).toHaveBeenCalled());
    expect(localStorage.getItem('token')).toBe('signup-token');
    expect(navigateMock).toHaveBeenCalledWith('/green-areas', { replace: true });
  });

  it('shows a validation error when passwords differ', async () => {
    renderWithRouter(<SignupPage />, { route: '/signup', path: '/signup' });

    await userEvent.type(screen.getByLabelText(/^benutzername/i), 'demo');
    await userEvent.type(screen.getByLabelText(/^e-mail-adresse/i), 'demo@example.com');
    await userEvent.type(screen.getByLabelText(/^passwort$/i), 'password');
    await userEvent.type(screen.getByLabelText(/passwort bestätigen/i), 'other');
    await userEvent.click(screen.getByRole('button', { name: /konto erstellen/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/passwörter stimmen nicht/i);
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
