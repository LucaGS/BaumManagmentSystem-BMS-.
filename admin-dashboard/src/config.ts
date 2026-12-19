/**
 * Adresse des Backends, zur Build-Zeit aus VITE_API_BASE_URL.
 * Ohne Variable: lokal http://localhost:5290, im Production-Build das Production-Backend.
 */
export const PRODUCTION_API_BASE_URL = 'https://spring-boot-production-8988.up.railway.app';
export const DEVELOPMENT_API_BASE_URL = 'http://localhost:5290';

export function resolveApiBaseUrl(configured: string | undefined, isDev: boolean): string {
  const value = configured?.trim();
  if (value) return value.replace(/\/+$/, '');
  return isDev ? DEVELOPMENT_API_BASE_URL : PRODUCTION_API_BASE_URL;
}

export const API_BASE_URL = resolveApiBaseUrl(import.meta.env.VITE_API_BASE_URL, import.meta.env.DEV);

/** Adresse der App für Zugangsdaten-Mails. Build-Variable VITE_APP_URL, sonst die Production-App. */
export const PRODUCTION_APP_URL = 'https://baum-verwaltungs-system.up.railway.app';
export const APP_URL = (import.meta.env.VITE_APP_URL?.trim() || PRODUCTION_APP_URL).replace(/\/+$/, '');
