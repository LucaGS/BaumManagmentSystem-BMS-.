import React, { Suspense, useEffect, useState } from 'react';
import { BrowserRouter, Link, Navigate, Route, Routes, useLocation, useNavigate, useParams } from 'react-router-dom';
import { mapTreesFromApi, type Tree } from '@/features/trees/types';
import AppHeader from '@/widgets/layout/AppHeader';
import MobileBottomNav from '@/widgets/layout/MobileBottomNav';
import CookieBanner from '@/widgets/layout/CookieBanner';
import HomePage from '@/features/landing/pages/HomePage';
import AboutPage from '@/features/landing/pages/AboutPage';
import ImprintPage from '@/features/landing/pages/ImprintPage';
import PrivacyPage from '@/features/landing/pages/PrivacyPage';
import LoginPage from '@/features/auth/pages/LoginPage';
import SignupRoute from '@/features/auth/pages/SignupRoute';
import RequestAccountPage from '@/features/auth/pages/RequestAccountPage';
import DemoBanner from '@/features/auth/components/DemoBanner';
import SettingsPage from '@/features/settings/pages/SettingsPage';
import { API_BASE_URL } from '@/shared/config/appConfig';
import { AUTH_TOKEN_CHANGED_EVENT, authFetch, clearStoredToken, getStoredToken, isDemoSession } from '@/shared/lib/auth';
import { useT } from '@/shared/i18n';
import { useSettings } from '@/shared/settings/useSettings';
import TutorialHost from '@/features/tutorial/components/TutorialHost';
import HelpWidget from '@/features/help/components/HelpWidget';
import WhatsNewHost from '@/features/whats-new/components/WhatsNewHost';
import { useTutorialDataVersion } from '@/features/tutorial/useTutorial';
import ToastHost from '@/shared/components/ToastHost';

/** Alte Links ("Kontrollen" war früher die Fälligkeitsliste) landen bei den fälligen Bäumen. */
const InspectionsRoute: React.FC = () => {
  const location = useLocation();
  const filter = new URLSearchParams(location.search).get('filter');
  if (filter === 'due' || filter === 'overdue') {
    return <Navigate to="/trees?filter=now" replace />;
  }
  return (
    <Suspense fallback={<RouteFallback />}>
      <InspectionListPage />
    </Suspense>
  );
};

/** Anmelden, Registrieren und Konto anfragen: ohne App-Navigation und Hinweisbanner. */
const isAuthPage = (pathname: string) => ['/login', '/signup', '/request-access'].includes(pathname);

const TreeList = React.lazy(() => import('@/features/trees/components/TreeList'));
const TreeDetails = React.lazy(() => import('@/features/trees/components/TreeDetails'));
const InspectionDetails = React.lazy(() => import('@/features/inspections/components/InspectionDetails'));
const InspectionListPage = React.lazy(() => import('@/features/inspections/pages/InspectionListPage'));
const InspectionFormPage = React.lazy(() => import('@/features/inspections/pages/InspectionFormPage'));
const GreenAreaList = React.lazy(() => import('@/features/green-areas/components/GreenAreaList'));
const DashboardPage = React.lazy(() => import('@/features/dashboard/pages/DashboardPage'));
const GreenAreaDetails = React.lazy(() => import('@/features/green-areas/components/GreenAreaDetails'));
const PublicSharePage = React.lazy(() => import('@/features/share-links/pages/PublicSharePage'));

type LocationState = {
  tree?: Tree;
  treeView?: 'overview' | 'inspections' | 'images';
};

type AuthStatus = 'checking' | 'authenticated' | 'unauthenticated';

const RouteFallback: React.FC = () => {
  const t = useT();
  return (
    <section>
      <div className="card shadow-sm border-0">
        <div className="card-body p-5 text-center text-muted">{t('Ansicht wird geladen...')}</div>
      </div>
    </section>
  );
};

const ProtectedRoute: React.FC<{
  authStatus: AuthStatus;
  children: React.ReactNode;
}> = ({ authStatus, children }) => {
  const location = useLocation();
  const t = useT();

  if (authStatus === 'checking') {
    return (
      <section>
        <div className="card shadow-sm border-0">
          <div className="card-body p-5 text-center text-muted">{t('Sitzung wird geprüft...')}</div>
        </div>
      </section>
    );
  }

  if (authStatus !== 'authenticated') {
    const from = `${location.pathname}${location.search}${location.hash}`;
    return <Navigate to="/login" replace state={{ from }} />;
  }

  return <>{children}</>;
};

const RoutedTreeDetails: React.FC = () => {
  const navigate = useNavigate();
  const t = useT();
  const { state } = useLocation() as { state?: LocationState };
  const { treeId } = useParams<{ treeId?: string }>();
  const locationTree = state?.tree;
  const initialTreeView = state?.treeView ?? 'overview';
  const [resolvedTree, setResolvedTree] = useState<Tree | null>(locationTree ?? null);
  const [isLoading, setIsLoading] = useState(!locationTree && Boolean(treeId));
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (locationTree) {
      setResolvedTree(locationTree);
      setIsLoading(false);
      setError(null);
    }
  }, [locationTree]);

  useEffect(() => {
    if (locationTree || !treeId) {
      return;
    }

    let isCancelled = false;

    const loadTree = async () => {
      setIsLoading(true);
      setError(null);

      try {
        const response = await authFetch(`${API_BASE_URL}/api/Trees/GetAll`);

        if (!response.ok) {
          throw new Error('Failed to load trees.');
        }

        const payload = await response.json();
        const trees = Array.isArray(payload) ? mapTreesFromApi(payload) : [];
        const numericTreeId = Number.parseInt(treeId, 10);
        const foundTree = trees.find((tree) => tree.id === numericTreeId) ?? null;

        if (!isCancelled) {
          setResolvedTree(foundTree);
          if (!foundTree) {
            setError('Baum konnte nicht geladen werden.');
          }
        }
      } catch (loadError) {
        if (!isCancelled) {
          console.error('Error loading tree:', loadError);
          setError('Baum konnte nicht geladen werden.');
          setResolvedTree(null);
        }
      } finally {
        if (!isCancelled) {
          setIsLoading(false);
        }
      }
    };

    loadTree();

    return () => {
      isCancelled = true;
    };
  }, [locationTree, treeId]);

  if (!resolvedTree && isLoading) {
    return (
      <section>
        <div className="card shadow-sm border-0">
          <div className="card-body p-5 text-center text-muted">{t('Baumdaten werden geladen...')}</div>
        </div>
      </section>
    );
  }

  return (
    <>
      {error && !resolvedTree && !isLoading && (
        <div className="alert alert-warning" role="alert">
          {t(error)}
        </div>
      )}
      <Suspense fallback={<RouteFallback />}>
        <TreeDetails
          tree={resolvedTree}
          onBack={() => navigate(-1)}
          initialView={initialTreeView}
        />
      </Suspense>
    </>
  );
};

const AppShell: React.FC = () => {
  const location = useLocation();
  const t = useT();
  const [{ language }] = useSettings();
  const tutorialDataVersion = useTutorialDataVersion();
  const [authStatus, setAuthStatus] = useState<AuthStatus>(() => (getStoredToken() ? 'checking' : 'unauthenticated'));
  const [authMessage, setAuthMessage] = useState<string | null>(() =>
    getStoredToken() ? 'Sitzung wird geprüft...' : 'Sie sind aktuell nicht eingeloggt.',
  );

  const verifyAuth = React.useCallback(async () => {
    const token = getStoredToken();

    if (!token) {
      setAuthStatus('unauthenticated');
      setAuthMessage('Sie sind aktuell nicht eingeloggt.');
      return;
    }

    setAuthStatus('checking');
    setAuthMessage('Sitzung wird geprüft...');

    try {
      const response = await authFetch(`${API_BASE_URL}/api/GreenAreas/GetAll`, {
        headers: {
          'Content-Type': 'application/json',
        },
      });

      if (response.ok) {
        setAuthStatus('authenticated');
        setAuthMessage(null);
        return;
      }

      if (response.status === 401 || response.status === 403) {
        clearStoredToken();
        setAuthStatus('unauthenticated');
        setAuthMessage('Ihre Sitzung ist abgelaufen. Bitte erneut einloggen.');
        return;
      }

      setAuthStatus('authenticated');
      setAuthMessage('Anmeldung konnte gerade nicht vollständig geprüft werden.');
    } catch (authError) {
      console.error('Error checking authentication status:', authError);
      setAuthStatus('authenticated');
      setAuthMessage('Anmeldung konnte gerade nicht geprüft werden.');
    }
  }, []);

  useEffect(() => {
    void verifyAuth();
  }, [verifyAuth]);

  useEffect(() => {
    const handleAuthChanged = () => {
      void verifyAuth();
    };

    window.addEventListener('storage', handleAuthChanged);
    window.addEventListener(AUTH_TOKEN_CHANGED_EVENT, handleAuthChanged as EventListener);
    return () => {
      window.removeEventListener('storage', handleAuthChanged);
      window.removeEventListener(AUTH_TOKEN_CHANGED_EVENT, handleAuthChanged as EventListener);
    };
  }, [verifyAuth]);

  const handleLogout = React.useCallback(() => {
    clearStoredToken();
    setAuthStatus('unauthenticated');
    setAuthMessage('Sie wurden abgemeldet.');
  }, []);

  // Erstbesucher nicht mit einer Warnung begrüßen: Hinweis nur, wenn eine Sitzung abgelaufen ist oder beendet wurde.
  const showUnauthenticatedBanner =
    authStatus === 'unauthenticated' &&
    authMessage !== null &&
    authMessage !== 'Sie sind aktuell nicht eingeloggt.' &&
    !isAuthPage(location.pathname);
  const showCheckingBanner = authStatus === 'checking';
  const showMobileBottomNav = authStatus === 'authenticated' && !isAuthPage(location.pathname);
  const showDemoBanner = authStatus === 'authenticated' && isDemoSession() && !isAuthPage(location.pathname);

  return (
    <div className={`app-shell d-flex flex-column min-vh-100${showMobileBottomNav ? ' app-shell--with-mobile-nav' : ''}`}>
      <AppHeader authStatus={authStatus} onLogout={handleLogout} />
      {(showCheckingBanner || showUnauthenticatedBanner) && (
        <div className="container app-container mt-3">
          <div className={`alert app-auth-banner ${showCheckingBanner ? 'alert-info' : 'alert-warning'}`} role="status">
            <div className="d-flex flex-column flex-md-row justify-content-between align-items-md-center gap-2">
              <span>{authMessage ? t(authMessage) : null}</span>
              {showUnauthenticatedBanner && (
                <Link to="/login" className="btn btn-sm btn-outline-secondary align-self-start align-self-md-center">
                  {t('Zur Anmeldung')}
                </Link>
              )}
            </div>
          </div>
        </div>
      )}
      {showDemoBanner && <DemoBanner />}
      <main className="app-main flex-grow-1 py-4 py-lg-5">
        <div className="container app-container">
          {/* key: beim Sprachwechsel (und nach dem Löschen der Tour-Beispieldaten) alle Seiten neu aufbauen. */}
          <Routes key={`${language}-${tutorialDataVersion}`}>
            <Route
              path="/"
              element={
                authStatus === 'authenticated' ? (
                  <Suspense fallback={<RouteFallback />}>
                    <DashboardPage />
                  </Suspense>
                ) : (
                  <HomePage />
                )
              }
            />
            <Route path="/about" element={<AboutPage />} />
            <Route path="/imprint" element={<ImprintPage />} />
            <Route path="/privacy" element={<PrivacyPage />} />
            <Route
              path="/settings"
              element={<SettingsPage isAuthenticated={authStatus === 'authenticated'} onLogout={handleLogout} />}
            />
            <Route
              path="/trees"
              element={
                <ProtectedRoute authStatus={authStatus}>
                  <Suspense fallback={<RouteFallback />}>
                    <TreeList />
                  </Suspense>
                </ProtectedRoute>
              }
            />
            <Route
              path="/trees/:treeId"
              element={
                <ProtectedRoute authStatus={authStatus}>
                  <RoutedTreeDetails />
                </ProtectedRoute>
              }
            />
            <Route
              path="/trees/:treeId/inspection"
              element={
                <ProtectedRoute authStatus={authStatus}>
                  <Suspense fallback={<RouteFallback />}>
                    <InspectionFormPage />
                  </Suspense>
                </ProtectedRoute>
              }
            />
            <Route
              path="/inspections"
              element={
                <ProtectedRoute authStatus={authStatus}>
                  <InspectionsRoute />
                </ProtectedRoute>
              }
            />
            <Route
              path="/inspections/:inspectionId/edit"
              element={
                <ProtectedRoute authStatus={authStatus}>
                  <Suspense fallback={<RouteFallback />}>
                    <InspectionFormPage />
                  </Suspense>
                </ProtectedRoute>
              }
            />
            <Route
              path="/inspections/:inspectionId"
              element={
                <ProtectedRoute authStatus={authStatus}>
                  <Suspense fallback={<RouteFallback />}>
                    <InspectionDetails />
                  </Suspense>
                </ProtectedRoute>
              }
            />
            <Route path="/login" element={<LoginPage />} />
            <Route path="/signup" element={<SignupRoute />} />
            <Route path="/request-access" element={<RequestAccountPage />} />
            <Route
              path="/green-areas"
              element={
                <ProtectedRoute authStatus={authStatus}>
                  <Suspense fallback={<RouteFallback />}>
                    <GreenAreaList />
                  </Suspense>
                </ProtectedRoute>
              }
            />
            <Route
              path="/green-areas/:greenAreaId/:greenAreaName"
              element={
                <ProtectedRoute authStatus={authStatus}>
                  <Suspense fallback={<RouteFallback />}>
                    <GreenAreaDetails />
                  </Suspense>
                </ProtectedRoute>
              }
            />
          </Routes>
        </div>
      </main>
      <footer className="app-footer text-center py-3 mt-auto">
        <div className="d-flex flex-column flex-md-row align-items-center justify-content-center gap-2 gap-md-3 px-3">
          <small>&copy; {new Date().getFullYear()} BMS</small>
          <Link to="/imprint" className="app-footer__link">
            {t('Impressum')}
          </Link>
          <Link to="/privacy" className="app-footer__link">
            {t('Datenschutz')}
          </Link>
        </div>
      </footer>
      {showMobileBottomNav && <MobileBottomNav />}
      <ToastHost />
      <CookieBanner />
      <TutorialHost isAuthenticated={authStatus === 'authenticated'} />
      <WhatsNewHost isAuthenticated={authStatus === 'authenticated'} />
      {showMobileBottomNav && <HelpWidget />}
    </div>
  );
};

const App: React.FC = () => (
  <BrowserRouter>
    <Routes>
      {/* Kundenansicht per Link: eigenständige Seite ohne App-Kopfzeile, Navigation und Login. */}
      <Route
        path="/freigabe/:token"
        element={
          <Suspense fallback={null}>
            <PublicSharePage />
          </Suspense>
        }
      />
      <Route path="*" element={<AppShell />} />
    </Routes>
  </BrowserRouter>
);

export default App;
