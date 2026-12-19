import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@/test/test-utils';
import App from '../App';

const fetchMock = vi.spyOn(global, 'fetch');

describe('App', () => {
  beforeEach(() => {
    fetchMock.mockReset();
    // Nicht gemockte Aufrufe (z. B. /api/Auth/Options für den Demo-Knopf) nicht ins Netz schicken.
    fetchMock.mockImplementation(async () => new Response('{}', { status: 404 }));
    localStorage.clear();
  });

  it('renders the home route with navigation and footer', () => {
    window.history.pushState({}, '', '/');
    render(<App />);

    expect(screen.getByRole('link', { name: /bms/i })).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: /konto anfragen/i }).length).toBeGreaterThan(0);
    expect(screen.getAllByRole('link', { name: /^anmelden$/i }).length).toBeGreaterThan(0);
    expect(screen.getAllByRole('link', { name: /datenschutz|datenschutzerklärung/i }).length).toBeGreaterThan(0);
    // Ausgeloggt auf der Startseite ist normal: kein Warnhinweis.
    expect(screen.queryByText(/nicht eingeloggt/i)).not.toBeInTheDocument();
    expect(screen.getByRole('heading', { name: /baum- und grünflächenverwaltung/i })).toBeInTheDocument();
    expect(screen.getByText(/bms/i, { selector: 'small' })).toBeInTheDocument();
  });

  it('renders the about page when navigated to /about', () => {
    window.history.pushState({}, '', '/about');
    render(<App />);
    expect(screen.getByRole('heading', { name: /über diese anwendung/i })).toBeInTheDocument();
  });

  it('renders the privacy page when navigated to /privacy', () => {
    window.history.pushState({}, '', '/privacy');
    render(<App />);
    expect(screen.getByRole('heading', { name: /datenschutzerklärung/i })).toBeInTheDocument();
    expect(screen.getByText(/lokale speicherung im browser/i)).toBeInTheDocument();
  });

  it('redirects unauthenticated users from protected routes to login', () => {
    window.history.pushState({}, '', '/green-areas');
    render(<App />);

    expect(screen.getByRole('heading', { name: /anmelden/i })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: /^grünflächen$/i })).not.toBeInTheDocument();
  });

  it('verifies the stored JWT on app load via green areas request', async () => {
    localStorage.setItem('token', 'jwt-token');
    fetchMock.mockResolvedValueOnce(
      new Response(JSON.stringify([]), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      })
    );

    window.history.pushState({}, '', '/');
    render(<App />);

    expect(await screen.findByRole('button', { name: /abmelden/i })).toBeInTheDocument();
    const [requestUrl, requestInit] = fetchMock.mock.calls[0] ?? [];
    expect(String(requestUrl)).toContain('/api/GreenAreas/GetAll');
    expect(requestInit).toBeTruthy();
    expect((requestInit?.headers as Headers).get('Authorization')).toBe('bearer jwt-token');
  });

  it('clears the token and shows a warning when jwt validation fails', async () => {
    localStorage.setItem('token', 'expired-token');
    fetchMock.mockResolvedValueOnce(new Response('{}', { status: 401 }));

    window.history.pushState({}, '', '/');
    render(<App />);

    expect(await screen.findByText(/sitzung ist abgelaufen/i)).toBeInTheDocument();
    expect(localStorage.getItem('token')).toBeNull();
  });
});
