import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useT } from '@/shared/i18n';
import { hasWhatsNewState, markAllWhatsNewSeen } from '@/features/whats-new/whatsNewStore';
import { startDemo } from '../authApi';
import { useAuthOptions } from '../useAuthOptions';

type DemoButtonProps = {
  className?: string;
};

/** "Demo ausprobieren": meldet ohne Passwort im gemeinsamen Demo-Konto an. Erscheint nur, wenn das Backend den Demo-Zugang anbietet. */
const DemoButton: React.FC<DemoButtonProps> = ({ className = 'btn btn-outline-success btn-lg px-4' }) => {
  const t = useT();
  const navigate = useNavigate();
  const { demo } = useAuthOptions();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  if (!demo) {
    return null;
  }

  const handleClick = async () => {
    setBusy(true);
    setError('');
    try {
      await startDemo();
      // Erstbesucher der Demo nicht mit "Das ist neu seit Ihrem letzten Besuch" begrüßen.
      if (!hasWhatsNewState()) {
        markAllWhatsNewSeen();
      }
      navigate('/', { replace: true });
    } catch (demoError) {
      setError(demoError instanceof Error ? t(demoError.message) : t('Der Demo-Zugang ist gerade nicht verfügbar.'));
      setBusy(false);
    }
  };

  return (
    <>
      <button type="button" className={className} onClick={handleClick} disabled={busy}>
        {busy ? t('Demo wird geöffnet …') : t('Demo ausprobieren')}
      </button>
      {error && (
        <div className="alert alert-danger mt-3 mb-0 w-100" role="alert">
          {error}
        </div>
      )}
    </>
  );
};

export default DemoButton;
