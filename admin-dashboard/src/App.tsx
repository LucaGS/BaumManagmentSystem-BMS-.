import { lazy, Suspense } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import { RequireAdmin } from './auth/RequireAdmin';
import { Layout } from './components/Layout';
import { Loading } from './components/ui';
import { LoginPage } from './pages/LoginPage';

const OverviewPage = lazy(() => import('./pages/OverviewPage'));
const UsersPage = lazy(() => import('./pages/UsersPage'));
const AccountRequestsPage = lazy(() => import('./pages/AccountRequestsPage'));
const ShareLinksPage = lazy(() => import('./pages/ShareLinksPage'));
const PlansPage = lazy(() => import('./pages/PlansPage'));
const InvoicesPage = lazy(() => import('./pages/InvoicesPage'));
const AiUsagePage = lazy(() => import('./pages/AiUsagePage'));
const FeatureFlagsPage = lazy(() => import('./pages/FeatureFlagsPage'));
const AnnouncementsPage = lazy(() => import('./pages/AnnouncementsPage'));
const SystemPage = lazy(() => import('./pages/SystemPage'));
const AuditLogPage = lazy(() => import('./pages/AuditLogPage'));

export function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route
        element={
          <RequireAdmin>
            <Layout />
          </RequireAdmin>
        }
      >
        <Route index element={<Lazy page={<OverviewPage />} />} />
        <Route path="users" element={<Lazy page={<UsersPage />} />} />
        <Route path="requests" element={<Lazy page={<AccountRequestsPage />} />} />
        <Route path="share-links" element={<Lazy page={<ShareLinksPage />} />} />
        <Route path="plans" element={<Lazy page={<PlansPage />} />} />
        <Route path="invoices" element={<Lazy page={<InvoicesPage />} />} />
        <Route path="ai" element={<Lazy page={<AiUsagePage />} />} />
        <Route path="flags" element={<Lazy page={<FeatureFlagsPage />} />} />
        <Route path="announcements" element={<Lazy page={<AnnouncementsPage />} />} />
        <Route path="system" element={<Lazy page={<SystemPage />} />} />
        <Route path="audit" element={<Lazy page={<AuditLogPage />} />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}

function Lazy({ page }: { page: React.ReactNode }) {
  return <Suspense fallback={<Loading />}>{page}</Suspense>;
}
