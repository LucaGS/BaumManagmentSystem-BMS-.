import { useState } from 'react';
import type { CreatedAccount } from '../api/types';
import { APP_URL } from '../config';

/** Mailtext mit Zugangsdaten. Geht über das Mailprogramm des Admins, das Backend verschickt nichts. */
export function credentialsMail(account: CreatedAccount, name?: string, isReset = false) {
  const greeting = name?.trim() ? `Hallo ${name.trim()},` : 'Hallo,';
  const intro = isReset
    ? 'hier ist dein neues Passwort für das Baum-Management-System.'
    : 'dein Konto für das Baum-Management-System ist eingerichtet.';
  const body = [
    greeting,
    '',
    intro,
    '',
    `Anmelden: ${APP_URL}/login`,
    `Benutzername: ${account.username}`,
    `Passwort: ${account.password}`,
    '',
    'Bitte ändere das Passwort nach der ersten Anmeldung unter Einstellungen → Konto → Passwort ändern.',
    '',
    'Viele Grüße',
  ].join('\n');
  const subject = isReset ? 'Neues Passwort für das Baum-Management-System' : 'Dein Zugang zum Baum-Management-System';
  return `mailto:${encodeURIComponent(account.email)}?subject=${encodeURIComponent(subject)}&body=${encodeURIComponent(body)}`;
}

/** Zeigt Benutzername und Passwort genau einmal an, mit Kopieren und Mail. */
export function Credentials({ account, name, isReset = false }: { account: CreatedAccount; name?: string; isReset?: boolean }) {
  const [copied, setCopied] = useState(false);
  const text = `Benutzername: ${account.username}\nPasswort: ${account.password}`;
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(text);
      setCopied(true);
    } catch {
      setCopied(false);
    }
  };
  return (
    <div className="credentials" role="status">
      <strong>{isReset ? 'Neues Passwort erzeugt' : 'Konto angelegt'}</strong>
      <p className="muted small">Das Passwort wird nur jetzt angezeigt. Schick es der Person, sie kann es danach in der App ändern.</p>
      <dl className="facts compact">
        <dt>Benutzername</dt>
        <dd className="mono">{account.username}</dd>
        <dt>Passwort</dt>
        <dd className="mono">{account.password}</dd>
        {account.email && (
          <>
            <dt>E-Mail</dt>
            <dd>{account.email}</dd>
          </>
        )}
      </dl>
      <div className="row gap wrap">
        <button type="button" className="btn small" onClick={copy}>
          {copied ? 'Kopiert' : 'Zugangsdaten kopieren'}
        </button>
        {account.email && (
          <a className="btn btn-primary small" href={credentialsMail(account, name, isReset)}>
            Per Mail schicken
          </a>
        )}
      </div>
    </div>
  );
}
