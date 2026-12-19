import { describe, expect, it } from 'vitest';
import { credentialsMail } from '../components/Credentials';
import { suggestUsername } from '../pages/AccountRequestsPage';

describe('Kontoanfragen', () => {
  it('schlägt einen einfachen Benutzernamen aus der E-Mail vor', () => {
    expect(suggestUsername('Jörg.Müller+bms@example.com')).toBe('jorg.mullerbms');
    expect(suggestUsername('a b@example.com')).toBe('ab');
  });

  it('baut die Zugangsdaten-Mail an die richtige Adresse mit Login-Link', () => {
    const href = credentialsMail({ id: 1, username: 'erika', email: 'erika@example.com', password: 'Kp7m-tR3x-9bWq' }, 'Erika');
    expect(href.startsWith('mailto:erika%40example.com?subject=')).toBe(true);
    const body = decodeURIComponent(href.split('body=')[1]);
    expect(body).toContain('Hallo Erika,');
    expect(body).toContain('/login');
    expect(body).toContain('Benutzername: erika');
    expect(body).toContain('Passwort: Kp7m-tR3x-9bWq');
  });
});
