import React, { useCallback, useEffect, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { openHelpChat, useHelpChatOpen } from '@/features/help/helpStore';
import { useTutorialState } from '@/features/tutorial/useTutorial';
import { MAX_RELEASES_SHOWN, RELEASES, type WhatsNewAction, type WhatsNewRelease } from '../releases';
import {
  closeWhatsNew,
  getUnseenReleases,
  hasWhatsNewState,
  markAllWhatsNewSeen,
  useWhatsNewManualOpen,
} from '../whatsNewStore';
import WhatsNewDialog from './WhatsNewDialog';
import '../whats-new.css';

type WhatsNewHostProps = {
  isAuthenticated: boolean;
};

/**
 * Zeigt nach einem Deploy einmal, was neu ist. Nur für eingeloggte Nutzer, nicht auf Login/Registrierung
 * und nie gleichzeitig mit Einführungstour oder Hilfe-Chat. Aus den Einstellungen jederzeit erneut zu öffnen.
 */
const WhatsNewHost: React.FC<WhatsNewHostProps> = ({ isAuthenticated }) => {
  const navigate = useNavigate();
  const location = useLocation();
  const tutorial = useTutorialState();
  const helpOpen = useHelpChatOpen();
  const manualOpen = useWhatsNewManualOpen();
  const [autoReleases, setAutoReleases] = useState<WhatsNewRelease[] | null>(null);

  const onAuthPage = location.pathname === '/login' || location.pathname === '/signup' || location.pathname === '/request-access';
  const tutorialIdle = tutorial.phase === 'idle';
  const canShow = isAuthenticated && !onAuthPage && tutorialIdle && !helpOpen;

  // Neu registriert (Tour läuft oder wird angeboten): Die Tour zeigt ohnehin alles, Neuigkeiten gelten als gesehen.
  useEffect(() => {
    if (isAuthenticated && !tutorialIdle && !hasWhatsNewState()) {
      markAllWhatsNewSeen();
    }
  }, [isAuthenticated, tutorialIdle]);

  // Einmal je App-Start prüfen, sobald das Popup erscheinen darf.
  useEffect(() => {
    if (canShow && autoReleases === null) {
      setAutoReleases(getUnseenReleases());
    }
  }, [autoReleases, canShow]);

  const close = useCallback(() => {
    markAllWhatsNewSeen();
    setAutoReleases([]);
    closeWhatsNew();
  }, []);

  const handleAction = useCallback(
    (action: WhatsNewAction) => {
      close();
      if ('helpChat' in action) {
        openHelpChat();
      } else {
        navigate(action.to);
      }
    },
    [close, navigate],
  );

  if (!isAuthenticated || onAuthPage || !tutorialIdle) {
    return null;
  }

  if (manualOpen) {
    return <WhatsNewDialog releases={RELEASES.slice(0, MAX_RELEASES_SHOWN)} onClose={close} onAction={handleAction} />;
  }

  if (canShow && autoReleases && autoReleases.length > 0) {
    return <WhatsNewDialog releases={autoReleases} onClose={close} onAction={handleAction} />;
  }

  return null;
};

export default WhatsNewHost;
