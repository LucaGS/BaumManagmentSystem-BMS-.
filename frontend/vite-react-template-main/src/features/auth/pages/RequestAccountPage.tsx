import React, { useState } from 'react';
import { Link } from 'react-router-dom';
import { useT } from '@/shared/i18n';
import { sendAccountRequest, type AccountRequestInput } from '../authApi';
import DemoButton from '../components/DemoButton';

const EMPTY: AccountRequestInput = { name: '', email: '', company: '', phone: '', message: '', website: '' };

/**
 * Konto anfragen. Selbst registrieren ist abgeschaltet: Die Anfrage landet im Admin-Dashboard,
 * dort wird das Konto angelegt und die Zugangsdaten gehen per Mail an die Person.
 */
const RequestAccountPage: React.FC = () => {
  const t = useT();
  const [form, setForm] = useState<AccountRequestInput>(EMPTY);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [sent, setSent] = useState(false);

  const update = (event: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) =>
    setForm({ ...form, [event.target.name]: event.target.value });

  const handleSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setError('');
    if (!form.name.trim() || !form.email.trim()) {
      setError(t('Bitte Name und E-Mail-Adresse angeben.'));
      return;
    }
    setBusy(true);
    try {
      await sendAccountRequest(form);
      setSent(true);
    } catch (submitError) {
      setError(submitError instanceof Error ? t(submitError.message) : t('Die Anfrage konnte nicht gesendet werden.'));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="container py-5 auth-shell">
      <div className="row justify-content-center">
        <div className="col-md-8 col-lg-6">
          <div className="card border-0 auth-card">
            <div className="card-body p-4 p-lg-5">
              <div className="auth-kicker text-center mb-2">{t('Neues Konto')}</div>
              <h2 className="h3 text-center mb-2">{t('Konto anfragen')}</h2>
              {sent ? (
                <div className="text-center" role="status">
                  <p className="lead mt-3">{t('Danke, Ihre Anfrage ist angekommen.')}</p>
                  <p className="text-muted">
                    {t('Wir richten Ihr Konto ein und schicken die Zugangsdaten an {email}.', { email: form.email.trim() })}
                  </p>
                  <div className="d-flex flex-column gap-2 mt-4">
                    <DemoButton className="btn btn-success btn-lg" />
                    <Link to="/login" className="btn btn-outline-secondary">
                      {t('Zur Anmeldung')}
                    </Link>
                  </div>
                </div>
              ) : (
                <>
                  <p className="text-muted text-center mb-4">
                    {t('Sagen Sie uns kurz, wer Sie sind. Wir richten das Konto ein und melden uns per E-Mail.')}
                  </p>
                  <form onSubmit={handleSubmit} noValidate>
                    <div className="mb-3">
                      <label htmlFor="requestName" className="form-label">
                        {t('Name')}
                      </label>
                      <input id="requestName" name="name" className="form-control" value={form.name} onChange={update} autoComplete="name" required />
                    </div>
                    <div className="mb-3">
                      <label htmlFor="requestEmail" className="form-label">
                        {t('E-Mail-Adresse')}
                      </label>
                      <input id="requestEmail" name="email" type="email" className="form-control" value={form.email} onChange={update} autoComplete="email" required />
                    </div>
                    <div className="row g-3 mb-3">
                      <div className="col-sm-7">
                        <label htmlFor="requestCompany" className="form-label">
                          {t('Firma (optional)')}
                        </label>
                        <input id="requestCompany" name="company" className="form-control" value={form.company} onChange={update} autoComplete="organization" />
                      </div>
                      <div className="col-sm-5">
                        <label htmlFor="requestPhone" className="form-label">
                          {t('Telefon (optional)')}
                        </label>
                        <input id="requestPhone" name="phone" type="tel" className="form-control" value={form.phone} onChange={update} autoComplete="tel" />
                      </div>
                    </div>
                    <div className="mb-4">
                      <label htmlFor="requestMessage" className="form-label">
                        {t('Nachricht (optional)')}
                      </label>
                      <textarea
                        id="requestMessage"
                        name="message"
                        className="form-control"
                        rows={3}
                        value={form.message}
                        onChange={update}
                        placeholder={t('z. B. wie viele Bäume Sie betreuen')}
                      />
                    </div>
                    {/* Honeypot gegen Bots: für Menschen unsichtbar und nicht per Tab erreichbar. */}
                    <div className="visually-hidden" aria-hidden="true">
                      <label htmlFor="requestWebsite">Website</label>
                      <input id="requestWebsite" name="website" tabIndex={-1} autoComplete="off" value={form.website} onChange={update} />
                    </div>
                    <button type="submit" className="btn btn-success w-100 btn-lg" disabled={busy}>
                      {busy ? t('Wird gesendet …') : t('Anfrage senden')}
                    </button>
                  </form>
                  {error && (
                    <div className="alert alert-danger mt-4 mb-0" role="alert">
                      {error}
                    </div>
                  )}
                  <div className="auth-alt mt-4 pt-3 border-top text-center">
                    <p className="text-muted small mb-2">{t('Erst einmal ansehen? Die Demo ist mit Beispieldaten eingerichtet.')}</p>
                    <DemoButton className="btn btn-outline-success" />
                    <p className="small mt-3 mb-0">
                      {t('Schon ein Konto?')} <Link to="/login">{t('Anmelden')}</Link>
                    </p>
                  </div>
                </>
              )}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
};

export default RequestAccountPage;
