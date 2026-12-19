import React from 'react';
import { useAuthOptions } from '../useAuthOptions';
import RequestAccountPage from './RequestAccountPage';
import SignupPage from './SignupPage';

/**
 * /signup: Solange Selbstregistrieren im Admin-Dashboard abgeschaltet ist (Standard),
 * erscheint das Formular "Konto anfragen". Ist es an, die alte Registrierung.
 */
const SignupRoute: React.FC = () => {
  const { selfSignup } = useAuthOptions();
  return selfSignup ? <SignupPage /> : <RequestAccountPage />;
};

export default SignupRoute;
