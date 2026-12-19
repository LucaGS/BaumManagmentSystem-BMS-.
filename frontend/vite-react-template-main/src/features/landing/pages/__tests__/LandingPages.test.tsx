import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, renderWithRouter, screen } from '@/test/test-utils';
import HomePage from '../HomePage';
import { resetAuthOptionsCache } from '@/features/auth/useAuthOptions';
import AboutPage from '../AboutPage';

describe('HomePage', () => {
  beforeEach(() => {
    // Die Startseite fragt, ob es den Demo-Zugang gibt.
    vi.spyOn(global, 'fetch').mockImplementation(async () =>
      new Response(JSON.stringify({ selfSignup: false, accountRequests: true, demo: true }), { status: 200, headers: { 'Content-Type': 'application/json' } }),
    );
  });

  it('renders welcome content', () => {
    renderWithRouter(<HomePage />, { route: '/', path: '/' });
    expect(
      screen.getByRole('heading', {
        name: /baum- und grünflächenverwaltung/i,
      })
    ).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /konto anfragen/i })).toHaveAttribute('href', '/request-access');
  });

  it('offers the demo when the backend provides it', async () => {
    resetAuthOptionsCache();
    renderWithRouter(<HomePage />, { route: '/', path: '/' });
    expect(await screen.findByRole('button', { name: /demo ausprobieren/i })).toBeInTheDocument();
  });

  it('keeps the login link', () => {
    renderWithRouter(<HomePage />, { route: '/', path: '/' });
    expect(screen.getByRole('link', { name: /^anmelden$/i })).toHaveAttribute('href', '/login');
    expect(screen.getByText(/schneller arbeitsfluss/i)).toBeInTheDocument();
  });
});

describe('AboutPage', () => {
  it('shows information text', () => {
    render(<AboutPage />);
    expect(screen.getByRole('heading', { name: /über diese anwendung/i })).toBeInTheDocument();
    expect(screen.getByText(/pflege und verwaltung/i)).toBeInTheDocument();
  });
});
