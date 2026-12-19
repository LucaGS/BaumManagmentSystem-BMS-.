import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { renderWithRouter, screen } from '@/test/test-utils';
import AppHeader from '../AppHeader';

describe('AppHeader', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  it('shows login and account request links when no token is present', () => {
    renderWithRouter(<AppHeader authStatus="unauthenticated" onLogout={vi.fn()} />);

    expect(screen.getByRole('link', { name: /^start$/i })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /^anmelden$/i })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /konto anfragen/i })).toHaveAttribute('href', '/request-access');
    expect(screen.queryByRole('link', { name: /registrieren/i })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: /datenschutz/i })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /abmelden/i })).not.toBeInTheDocument();
  });

  it('shows logout when authenticated and calls logout on click', async () => {
    const onLogout = vi.fn();

    renderWithRouter(<AppHeader authStatus="authenticated" onLogout={onLogout} />);

    const logoutButton = await screen.findByRole('button', { name: /abmelden/i });
    expect(logoutButton).toBeInTheDocument();

    await userEvent.click(logoutButton);

    expect(onLogout).toHaveBeenCalled();
  });
});
