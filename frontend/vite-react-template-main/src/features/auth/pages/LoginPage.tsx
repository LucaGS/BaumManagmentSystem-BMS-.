import React, { useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { API_BASE_URL } from '@/shared/config/appConfig';
import { storeToken } from '@/shared/lib/auth';
import { translate as t } from '@/shared/i18n';
import DemoButton from '../components/DemoButton';

type AuthLocationState = {
  from?: string;
};

const LoginPage: React.FC = () => {
  const navigate = useNavigate();
  const location = useLocation();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [username, setUsername] = useState('');
  const [error, setError] = useState('');
  const redirectTarget = (location.state as AuthLocationState | undefined)?.from || '/green-areas';

  const handleSubmit = async (e: React.FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    try {
      setError('');
      const response = await fetch(`${API_BASE_URL}/api/Auth/Login`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email, password, username }),
      });

      if (!response.ok) {
        throw new Error(t('Login fehlgeschlagen. Bitte Zugangsdaten prüfen.'));
      }

      const data = await response.json();

      if (data.token) {
        storeToken(data.token);
        navigate(redirectTarget, { replace: true });
      } else {
        throw new Error(t('Login erfolgreich, aber Rückmeldung fehlt.'));
      }
    } catch (submitError) {
      console.error('Error during login:', submitError);
      setError(submitError instanceof Error ? submitError.message : t('Unbekannter Fehler'));
    }
  };

  return (
    <div className="container py-5 auth-shell">
      <div className="row justify-content-center">
        <div className="col-md-6 col-lg-5">
          <div className="card border-0 auth-card">
            <div className="card-body p-4 p-lg-5">
              <div className="auth-kicker text-center mb-2">{t('Sicher anmelden')}</div>
              <h2 className="h3 mb-4 text-center">{t('Anmelden')}</h2>
              <form onSubmit={handleSubmit}>
                <div className="mb-3">
                  <label htmlFor="loginEmail" className="form-label">
                    {t('E-Mail-Adresse')}
                  </label>
                  <input
                    id="loginEmail"
                    type="email"
                    className="form-control"
                    value={email}
                    onChange={(event) => setEmail(event.target.value)}
                    required
                    placeholder="name@example.com"
                  />
                </div>
                <div className="mb-3">
                  <label htmlFor="loginUsername" className="form-label">
                    {t('Benutzername')}
                  </label>
                  <input
                    id="loginUsername"
                    type="text"
                    className="form-control"
                    value={username}
                    onChange={(event) => setUsername(event.target.value)}
                    required
                    placeholder={t('Benutzername')}
                  />
                </div>
                <div className="mb-4">
                  <label htmlFor="loginPassword" className="form-label">
                    {t('Passwort')}
                  </label>
                  <input
                    id="loginPassword"
                    type="password"
                    className="form-control"
                    value={password}
                    onChange={(event) => setPassword(event.target.value)}
                    required
                  />
                </div>
                <button type="submit" className="btn btn-success w-100 btn-lg">
                  {t('Einloggen')}
                </button>
              </form>
              {error && (
                <div className="alert alert-danger mt-4 mb-0" role="alert">
                  {error}
                </div>
              )}
              <div className="auth-alt mt-4 pt-3 border-top text-center">
                <p className="text-muted small mb-2">{t('Noch kein Konto? Die Demo ist mit Beispieldaten eingerichtet.')}</p>
                <div className="d-grid gap-2">
                  <DemoButton className="btn btn-outline-success" />
                  <Link to="/request-access" className="btn btn-link">
                    {t('Konto anfragen')}
                  </Link>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
};

export default LoginPage;
