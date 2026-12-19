import { useEffect, useState } from 'react';
import { FALLBACK_AUTH_OPTIONS, fetchAuthOptions, type AuthOptions } from './authApi';

let cached: Promise<AuthOptions> | null = null;

/** Lädt einmal pro Seitenaufruf, was Login- und Startseite anbieten (Demo, Selbstregistrierung). */
export const useAuthOptions = (): AuthOptions & { loaded: boolean } => {
  const [options, setOptions] = useState<AuthOptions & { loaded: boolean }>({ ...FALLBACK_AUTH_OPTIONS, loaded: false });
  useEffect(() => {
    let active = true;
    cached ??= fetchAuthOptions();
    cached.then((value) => active && setOptions({ ...value, loaded: true }));
    return () => {
      active = false;
    };
  }, []);
  return options;
};

/** Nur für Tests. */
export const resetAuthOptionsCache = () => {
  cached = null;
};
