import React from 'react';
import { Link } from 'react-router-dom';
import { translate as t } from '@/shared/i18n';
import DemoButton from '@/features/auth/components/DemoButton';

const steps = [
  {
    title: '1. Grünflächen und Bäume anlegen',
    text: 'Flächen Ihrer Kunden anlegen und Bäume direkt vor Ort per GPS erfassen.',
  },
  {
    title: '2. Kontrollieren',
    text: 'Befunde antippen, Maßnahmen mit Frist wählen, Verkehrssicherheit festlegen. Die nächste Kontrolle wird automatisch geplant.',
  },
  {
    title: '3. Berichten',
    text: 'Protokolle und Baumberichte als PDF, Kunden-Link und Erinnerung an fällige Maßnahmen.',
  },
];

const HomePage: React.FC = () => (
  <section className="apple-home py-4 py-lg-5">
    <div className="apple-hero card border-0 mb-4 mb-lg-5 overflow-hidden">
      <div className="card-body p-4 p-lg-5">
        <div className="row align-items-center g-4">
          <div className="col-lg-7 text-start">
            <div className="apple-kicker mb-3">{t('Für Baumkontrolleure')}</div>
            <h1 className="display-4 fw-semibold mb-3">{t('Baum- und Grünflächenverwaltung')}{' '}</h1>
            <p className="lead text-muted mb-4">
              {t('Bäume Ihrer Kunden erfassen, Kontrollen vor Ort dokumentieren und Berichte auf Knopfdruck erstellen.')}
            </p>
            <div className="d-flex flex-wrap gap-3">
              <DemoButton className="btn btn-success btn-lg px-4" />
              <Link to="/request-access" className="btn btn-outline-success btn-lg px-4">
                {t('Konto anfragen')}
              </Link>
              <Link to="/login" className="btn btn-outline-secondary btn-lg px-4">
                {t('Anmelden')}
              </Link>
            </div>
          </div>
          <div className="col-lg-5">
            <div className="apple-hero-panel p-3 p-lg-4">
              <div className="apple-hero-panel__title mb-3">{t('Schneller Arbeitsfluss')}</div>
              <div className="apple-stat-row">
                <span>{t('Erfassen')}</span>
                <strong>{t('Kontrollen mit Befunden')}</strong>
              </div>
              <div className="apple-stat-row">
                <span>{t('Dokumentieren')}</span>
                <strong>{t('Bilder, Maße, Standorte')}</strong>
              </div>
              <div className="apple-stat-row">
                <span>{t('Exportieren')}</span>
                <strong>{t('PDFs für Außendienst und Archiv')}</strong>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div className="row g-4">
      {steps.map((step) => (
        <div key={step.title} className="col-md-4">
          <div className="card h-100 border-0 apple-step-card">
            <div className="card-body d-flex flex-column">
              <div className="apple-step-index mb-3">{t(step.title)}</div>
              <p className="text-muted flex-grow-1 mb-0">{t(step.text)}</p>
            </div>
          </div>
        </div>
      ))}
    </div>
  </section>
);

export default HomePage;
