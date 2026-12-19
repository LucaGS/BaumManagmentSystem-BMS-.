import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { getLocale, useT } from '@/shared/i18n';
import { fetchCurrentAccount } from '../authApi';

/** Hinweis im Demo-Konto: Daten sind geteilt und werden zurückgesetzt, eigenes Konto anfragen. */
const DemoBanner: React.FC = () => {
  const t = useT();
  const [nextResetAt, setNextResetAt] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    void fetchCurrentAccount().then((account) => {
      if (active && account?.nextResetAt) setNextResetAt(account.nextResetAt);
    });
    return () => {
      active = false;
    };
  }, []);

  const resetText = nextResetAt
    ? t('Alles, was Sie hier anlegen, sehen auch andere Besucher. Die Daten werden am {date} um {time} Uhr zurückgesetzt.', {
        date: new Date(nextResetAt).toLocaleDateString(getLocale(), { day: '2-digit', month: '2-digit' }),
        time: new Date(nextResetAt).toLocaleTimeString(getLocale(), { hour: '2-digit', minute: '2-digit' }),
      })
    : t('Alles, was Sie hier anlegen, sehen auch andere Besucher. Die Daten werden täglich zurückgesetzt.');

  return (
    <div className="container app-container mt-3">
      <div className="alert alert-info demo-banner d-flex flex-column flex-md-row justify-content-between align-items-md-center gap-2 mb-0" role="status">
        <span>
          <strong>{t('Demo-Modus')}</strong> · {resetText}
        </span>
        <Link to="/request-access" className="btn btn-sm btn-success align-self-start align-self-md-center text-nowrap">
          {t('Eigenes Konto anfragen')}
        </Link>
      </div>
    </div>
  );
};

export default DemoBanner;
