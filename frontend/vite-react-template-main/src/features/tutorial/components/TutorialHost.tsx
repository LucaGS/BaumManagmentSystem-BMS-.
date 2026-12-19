import React, { useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { useTutorialState } from '../useTutorial';
import {
  beginTutorial,
  finishTutorial,
  hasTutorialData,
  resetTutorial,
  resumeTutorial,
} from '../tutorialStore';
import { getResumeStepIndex } from '../tutorialSteps';
import TutorialWelcome from './TutorialWelcome';
import TutorialRunner from './TutorialRunner';
import TutorialFinale from './TutorialFinale';
import '../tutorial.css';

type TutorialHostProps = {
  isAuthenticated: boolean;
};

/**
 * Bindet die Einführungstour in die App ein. Sie erscheint nur für eingeloggte Nutzer:
 * automatisch nach der Registrierung und manuell aus den Einstellungen.
 */
const TutorialHost: React.FC<TutorialHostProps> = ({ isAuthenticated }) => {
  const state = useTutorialState();
  const location = useLocation();

  useEffect(() => {
    document.documentElement.classList.toggle('tutorial-active', state.phase !== 'idle');
    return () => document.documentElement.classList.remove('tutorial-active');
  }, [state.phase]);

  // Ein unterbrochener Einzelablauf wird nicht fortgesetzt, sondern nur aufgeräumt: Er ist kurz und
  // lässt sich aus dem Hilfe-Chat jederzeit neu starten.
  useEffect(() => {
    if (isAuthenticated && state.phase === 'interrupted' && state.workflow) {
      finishTutorial(false);
    }
  }, [isAuthenticated, state.phase, state.workflow]);

  if (!isAuthenticated || location.pathname === '/login' || location.pathname === '/signup' || location.pathname === '/request-access') {
    return null;
  }

  switch (state.phase) {
    case 'welcome':
      return (
        <TutorialWelcome
          onStart={beginTutorial}
          onLater={() => (hasTutorialData(state.created) ? finishTutorial(false) : resetTutorial())}
        />
      );
    case 'interrupted':
      if (state.workflow) {
        return null;
      }
      return (
        <TutorialWelcome
          variant="resume"
          onStart={() => resumeTutorial(getResumeStepIndex(state.created))}
          onLater={() => (hasTutorialData(state.created) ? finishTutorial(false) : resetTutorial())}
        />
      );
    case 'running':
      return <TutorialRunner stepIndex={state.stepIndex} workflow={state.workflow} />;
    case 'finale':
      return <TutorialFinale completed={state.completed} workflow={state.workflow} />;
    default:
      return null;
  }
};

export default TutorialHost;
