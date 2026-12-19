import React, { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useT } from '@/shared/i18n';
import { useSettings } from '@/shared/settings/useSettings';
import { DEFAULT_SETTINGS, type Language, type ThemePreference } from '@/shared/settings/settingsStore';
import { clearTreeImageCache } from '@/features/trees/utils/treeImageCache';
import { openTutorialWelcome } from '@/features/tutorial/tutorialStore';
import { openWhatsNew } from '@/features/whats-new/whatsNewStore';
import { openHelpChat } from '@/features/help/helpStore';
import { useTutorialState } from '@/features/tutorial/useTutorial';
import AccountSettings from '@/features/auth/components/AccountSettings';

type Option<T extends string> = { value: T; label: string; hint?: string };

const SegmentedControl = <T extends string>({
  label,
  options,
  value,
  onChange,
}: {
  label: string;
  options: Option<T>[];
  value: T;
  onChange: (value: T) => void;
}) => (
  <div
    className="view-toggle settings-segmented"
    style={{ gridTemplateColumns: `repeat(${options.length}, minmax(0, 1fr))` }}
    role="radiogroup"
    aria-label={label}
  >
    {options.map((option) => {
      const active = option.value === value;
      return (
        <button
          key={option.value}
          type="button"
          role="radio"
          aria-checked={active}
          className={`btn view-toggle__button${active ? ' view-toggle__button--active' : ''}`}
          onClick={() => onChange(option.value)}
        >
          {option.label}
        </button>
      );
    })}
  </div>
);

type SettingsPageProps = {
  isAuthenticated?: boolean;
  onLogout?: () => void;
};

const SettingsPage: React.FC<SettingsPageProps> = ({ isAuthenticated = false, onLogout }) => {
  const t = useT();
  const [settings, updateSettings] = useSettings();
  const [cacheCleared, setCacheCleared] = useState(false);
  const navigate = useNavigate();
  const tutorial = useTutorialState();
  const tutorialBusy = tutorial.phase !== 'idle';

  const startTutorial = () => {
    openTutorialWelcome();
    navigate('/');
  };

  const themeOptions: Option<ThemePreference>[] = [
    { value: 'system', label: t('Automatisch') },
    { value: 'light', label: t('Hell') },
    { value: 'dark', label: t('Dunkel') },
  ];

  // Sprachnamen immer in der jeweiligen Sprache selbst, damit man sie auch ohne Deutschkenntnisse findet.
  const languageOptions: Option<Language>[] = [
    { value: 'de', label: 'Deutsch' },
    { value: 'en', label: 'English' },
  ];

  const isDefault =
    settings.theme === DEFAULT_SETTINGS.theme && settings.language === DEFAULT_SETTINGS.language;

  return (
    <section className="settings-page">
      <h1 className="app-page-title mb-4">{t('Einstellungen')}</h1>

      <div className="settings-group">
        <h2 className="settings-group__title">{t('Darstellung')}</h2>
        <div className="settings-group__body">
          <div className="settings-row settings-row--stacked">
            <div>
              <div className="settings-row__label">{t('Erscheinungsbild')}</div>
              <div className="settings-row__hint">
                {t('„Automatisch“ folgt der Einstellung Ihres Geräts.')}
              </div>
            </div>
            <SegmentedControl
              label={t('Erscheinungsbild')}
              options={themeOptions}
              value={settings.theme}
              onChange={(theme) => updateSettings({ theme })}
            />
          </div>
        </div>
      </div>

      <div className="settings-group">
        <h2 className="settings-group__title">{t('Sprache')}</h2>
        <div className="settings-group__body">
          <div className="settings-row settings-row--stacked">
            <div>
              <div className="settings-row__label">{t('Sprache der Oberfläche')}</div>
              <div className="settings-row__hint">
                {t(
                  'Betrifft Menüs, Schaltflächen und Hinweise. Ihre eigenen Einträge wie Baumnamen oder Notizen sowie PDF-Berichte bleiben unverändert.',
                )}
              </div>
            </div>
            <SegmentedControl
              label={t('Sprache der Oberfläche')}
              options={languageOptions}
              value={settings.language}
              onChange={(language) => updateSettings({ language })}
            />
          </div>
        </div>
      </div>

      <div className="settings-group">
        <h2 className="settings-group__title">{t('Speicher')}</h2>
        <div className="settings-group__body">
          <div className="settings-row">
            <div>
              <div className="settings-row__label">{t('Zwischengespeicherte Bilder')}</div>
              <div className="settings-row__hint">
                {cacheCleared
                  ? t('Bilder werden beim nächsten Öffnen neu geladen.')
                  : t('Baumbilder dieser Sitzung aus dem Speicher entfernen.')}
              </div>
            </div>
            <button
              type="button"
              className="btn btn-outline-secondary btn-sm"
              onClick={() => {
                clearTreeImageCache();
                setCacheCleared(true);
              }}
              disabled={cacheCleared}
            >
              {cacheCleared ? t('Geleert') : t('Leeren')}
            </button>
          </div>
          <div className="settings-row">
            <div>
              <div className="settings-row__label">{t('Einstellungen zurücksetzen')}</div>
              <div className="settings-row__hint">{t('Automatische Darstellung und Deutsch.')}</div>
            </div>
            <button
              type="button"
              className="btn btn-outline-secondary btn-sm"
              onClick={() => updateSettings(DEFAULT_SETTINGS)}
              disabled={isDefault}
            >
              {t('Zurücksetzen')}
            </button>
          </div>
        </div>
        <p className="settings-group__footer">
          {t('Einstellungen werden nur auf diesem Gerät gespeichert.')}
        </p>
      </div>

      <div className="settings-group" data-tour="settings-help">
        <h2 className="settings-group__title">{t('Hilfe')}</h2>
        <div className="settings-group__body">
          <div className="settings-row">
            <div>
              <div className="settings-row__label">{t('Einführung')}</div>
              <div className="settings-row__hint">
                {isAuthenticated
                  ? t('Geführte Tour durch alle Abläufe – von der Grünfläche bis zum PDF. Beispieldaten werden danach wieder gelöscht.')
                  : t('Nach dem Anmelden verfügbar.')}
              </div>
            </div>
            <button
              type="button"
              className="btn btn-success btn-sm"
              onClick={startTutorial}
              disabled={!isAuthenticated || tutorialBusy}
            >
              {t('Starten')}
            </button>
          </div>
          <div className="settings-row">
            <div>
              <div className="settings-row__label">{t('Neuigkeiten')}</div>
              <div className="settings-row__hint">
                {isAuthenticated
                  ? t('Neue Funktionen der letzten Updates noch einmal ansehen.')
                  : t('Nach dem Anmelden verfügbar.')}
              </div>
            </div>
            <button
              type="button"
              className="btn btn-outline-secondary btn-sm"
              onClick={openWhatsNew}
              disabled={!isAuthenticated || tutorialBusy}
            >
              {t('Ansehen')}
            </button>
          </div>
          <div className="settings-row">
            <div>
              <div className="settings-row__label">{t('Hilfe-Chat')}</div>
              <div className="settings-row__hint">
                {isAuthenticated
                  ? t('Häufige Fragen, Schritt-für-Schritt-Anleitungen und direkter Kontakt per E-Mail.')
                  : t('Nach dem Anmelden verfügbar.')}
              </div>
            </div>
            <button
              type="button"
              className="btn btn-outline-secondary btn-sm"
              onClick={openHelpChat}
              disabled={!isAuthenticated || tutorialBusy}
            >
              {t('Öffnen')}
            </button>
          </div>
        </div>
      </div>

      <div className="settings-group">
        <h2 className="settings-group__title">{t('Info')}</h2>
        <div className="settings-group__body">
          <Link to="/about" className="settings-row settings-row--link">
            <span className="settings-row__label">{t('Über uns')}</span>
            <span aria-hidden="true">›</span>
          </Link>
          <Link to="/imprint" className="settings-row settings-row--link">
            <span className="settings-row__label">{t('Impressum')}</span>
            <span aria-hidden="true">›</span>
          </Link>
          <Link to="/privacy" className="settings-row settings-row--link">
            <span className="settings-row__label">{t('Datenschutz')}</span>
            <span aria-hidden="true">›</span>
          </Link>
        </div>
      </div>

      {isAuthenticated && onLogout && (
        <div className="settings-group">
          <h2 className="settings-group__title">{t('Konto')}</h2>
          <div className="settings-group__body">
            <AccountSettings />
            <button type="button" className="settings-row settings-row--link settings-row--danger w-100 text-start" onClick={onLogout}>
              <span className="settings-row__label">{t('Abmelden')}</span>
            </button>
          </div>
        </div>
      )}
    </section>
  );
};

export default SettingsPage;
