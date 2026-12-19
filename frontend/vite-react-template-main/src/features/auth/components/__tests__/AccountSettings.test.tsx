import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { renderWithRouter, screen, waitFor } from '@/test/test-utils';
import AccountSettings from '../AccountSettings';

const token = (payload: Record<string, unknown>) =>
  'eyJhbGciOiJIUzUxMiJ9.' + btoa(JSON.stringify(payload)).replace(/=+$/, '') + '.sig';

describe('AccountSettings', () => {
  const fetchMock = vi.spyOn(global, 'fetch');

  beforeEach(() => {
    fetchMock.mockReset();
    localStorage.clear();
  });

  it('has no account management in the demo account', () => {
    localStorage.setItem('token', token({ unique_name: 'demo', demo: 'true' }));
    renderWithRouter(<AccountSettings />);

    expect(screen.getByText(/kein passwort und keine kontoverwaltung/i)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /eigenes konto anfragen/i })).toHaveAttribute('href', '/request-access');
    expect(screen.queryByRole('button', { name: /passwort ändern/i })).not.toBeInTheDocument();
  });

  it('changes the password for a normal account', async () => {
    localStorage.setItem('token', token({ unique_name: 'erika' }));
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }));
    renderWithRouter(<AccountSettings />);

    await userEvent.click(screen.getByRole('button', { name: /passwort ändern/i }));
    await userEvent.type(screen.getByLabelText(/aktuelles passwort/i), 'Start-Pass-1');
    await userEvent.type(screen.getByLabelText(/^neues passwort$/i), 'MeinNeues123');
    await userEvent.type(screen.getByLabelText(/neues passwort wiederholen/i), 'MeinNeues123');
    await userEvent.click(screen.getByRole('button', { name: /passwort speichern/i }));

    await waitFor(() => expect(screen.getByText(/passwort geändert/i)).toBeInTheDocument());
    const [url, init] = fetchMock.mock.calls[0];
    expect(String(url)).toContain('/api/Auth/ChangePassword');
    expect(JSON.parse(String(init?.body))).toEqual({ currentPassword: 'Start-Pass-1', newPassword: 'MeinNeues123' });
    // Das Token bleibt erhalten.
    expect(localStorage.getItem('token')).not.toBeNull();
  });

  it('checks length and repetition before sending', async () => {
    localStorage.setItem('token', token({ unique_name: 'erika' }));
    renderWithRouter(<AccountSettings />);

    await userEvent.click(screen.getByRole('button', { name: /passwort ändern/i }));
    await userEvent.type(screen.getByLabelText(/^neues passwort$/i), 'kurz');
    await userEvent.click(screen.getByRole('button', { name: /passwort speichern/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/mindestens 8 zeichen/i);
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
