import React, { useState } from 'react';
import { Link } from 'react-router-dom';
import { useT } from '@/shared/i18n';
import { getCurrentUserName, isDemoSession } from '@/shared/lib/auth';
import { changePassword } from '../authApi';

/** Konto-Zeilen in den Einstellungen: Passwort ändern. Im Demo-Konto gibt es keine Kontoverwaltung. */
const AccountSettings: React.FC = () => {
  const t = useT();
  const [open, setOpen] = useState(false);
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [repeat, setRepeat] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [done, setDone] = useState(false);

  if (isDemoSession()) {
    return (
      <div className="settings-row settings-row--stacked">
        <div>
          <div className="settings-row__label">{t('Demo-Konto')}</div>
          <div className="settings-row__hint">
            {t('Das Demo-Konto teilen sich alle Besucher. Es hat kein Passwort und keine Kontoverwaltung.')}
          </div>
        </div>
        <Link to="/request-access" className="btn btn-success btn-sm align-self-start">
          {t('Eigenes Konto anfragen')}
        </Link>
      </div>
    );
  }

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setError('');
    if (next.length < 8) {
      setError(t('Das neue Passwort muss mindestens 8 Zeichen haben.'));
      return;
    }
    if (next !== repeat) {
      setError(t('Die Passwörter stimmen nicht überein.'));
      return;
    }
    setBusy(true);
    try {
      await changePassword(current, next);
      setDone(true);
      setOpen(false);
      setCurrent('');
      setNext('');
      setRepeat('');
    } catch (changeError) {
      setError(changeError instanceof Error ? t(changeError.message) : t('Das Passwort konnte nicht geändert werden.'));
    } finally {
      setBusy(false);
    }
  };

  const userName = getCurrentUserName();

  return (
    <div className="settings-row settings-row--stacked">
      <div>
        <div className="settings-row__label">{t('Passwort')}</div>
        <div className="settings-row__hint">
          {done
            ? t('Passwort geändert.')
            : userName
              ? t('Angemeldet als {name}.', { name: userName })
              : t('Passwort für dieses Konto ändern.')}
        </div>
      </div>
      {open ? (
        <form className="d-grid gap-2" onSubmit={submit} noValidate>
          {/* Für Passwortmanager: Benutzername gehört zum Formular. */}
          <input type="text" name="username" autoComplete="username" value={userName ?? ''} readOnly hidden />
          <label className="form-label mb-0" htmlFor="currentPassword">
            {t('Aktuelles Passwort')}
          </label>
          <input id="currentPassword" type="password" className="form-control" autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} />
          <label className="form-label mb-0" htmlFor="newPassword">
            {t('Neues Passwort')}
          </label>
          <input id="newPassword" type="password" className="form-control" autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} />
          <label className="form-label mb-0" htmlFor="newPasswordRepeat">
            {t('Neues Passwort wiederholen')}
          </label>
          <input id="newPasswordRepeat" type="password" className="form-control" autoComplete="new-password" value={repeat} onChange={(e) => setRepeat(e.target.value)} />
          {error && (
            <div className="alert alert-danger mb-0" role="alert">
              {error}
            </div>
          )}
          <div className="d-flex gap-2">
            <button type="submit" className="btn btn-success btn-sm" disabled={busy}>
              {t('Passwort speichern')}
            </button>
            <button type="button" className="btn btn-outline-secondary btn-sm" onClick={() => setOpen(false)} disabled={busy}>
              {t('Abbrechen')}
            </button>
          </div>
        </form>
      ) : (
        <button type="button" className="btn btn-outline-secondary btn-sm align-self-start" onClick={() => { setOpen(true); setDone(false); }}>
          {t('Passwort ändern')}
        </button>
      )}
    </div>
  );
};

export default AccountSettings;
