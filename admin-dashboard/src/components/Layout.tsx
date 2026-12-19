import { useEffect, useState } from 'react';
import { NavLink, Outlet, useLocation } from 'react-router-dom';
import { apiFetch } from '../api/client';
import type { AccountRequestList } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { API_BASE_URL } from '../config';

const sections = [
  {
    title: 'Betrieb',
    items: [
      { to: '/', label: 'Übersicht', icon: '◎', end: true },
      { to: '/users', label: 'Nutzer', icon: '◉' },
      { to: '/requests', label: 'Kontoanfragen', icon: '✚' },
      { to: '/share-links', label: 'Kunden-Links', icon: '⛓' },
      { to: '/ai', label: 'KI-Nutzung', icon: '✦' },
    ],
  },
  {
    title: 'Monetarisierung',
    items: [
      { to: '/plans', label: 'Tarife', icon: '▤' },
      { to: '/invoices', label: 'Rechnungen', icon: '€' },
      { to: '/flags', label: 'Feature-Flags', icon: '⚑' },
      { to: '/announcements', label: 'Ankündigungen', icon: '✉' },
    ],
  },
  {
    title: 'System',
    items: [
      { to: '/system', label: 'Systemstatus', icon: '♥' },
      { to: '/audit', label: 'Audit-Log', icon: '☰' },
    ],
  },
];

export function Layout() {
  const { username, logout } = useAuth();
  const [open, setOpen] = useState(false);
  const host = API_BASE_URL.replace(/^https?:\/\//, '');
  const openRequests = useOpenRequests();

  return (
    <div className={`shell ${open ? 'nav-open' : ''}`}>
      <aside className="sidebar">
        <div className="brand">
          <img src="/favicon.svg" alt="" width={28} height={28} />
          <div>
            <strong>BMS Admin</strong>
            <span className="muted small" title={API_BASE_URL}>
              {host}
            </span>
          </div>
        </div>
        <nav aria-label="Hauptnavigation">
          {sections.map((s) => (
            <div key={s.title} className="nav-section">
              <span className="nav-title">{s.title}</span>
              {s.items.map((item) => (
                <NavLink key={item.to} to={item.to} end={item.end} onClick={() => setOpen(false)} className={({ isActive }) => (isActive ? 'active' : '')}>
                  <span aria-hidden="true" className="nav-icon">
                    {item.icon}
                  </span>
                  {item.label}
                  {item.to === '/requests' && openRequests > 0 && (
                    <span className="nav-count" aria-label={`${openRequests} offen`}>
                      {openRequests}
                    </span>
                  )}
                </NavLink>
              ))}
            </div>
          ))}
        </nav>
        <div className="sidebar-foot">
          <span className="small">
            Angemeldet als <strong>{username}</strong>
          </span>
          <button type="button" className="btn btn-ghost small" onClick={logout}>
            Abmelden
          </button>
        </div>
      </aside>
      <div className="main">
        <div className="topbar">
          <button type="button" className="btn btn-ghost" onClick={() => setOpen((o) => !o)} aria-label="Menü">
            ☰
          </button>
          <strong>BMS Admin</strong>
        </div>
        <main>
          <Outlet />
        </main>
      </div>
      {open && <div className="nav-backdrop" onClick={() => setOpen(false)} />}
    </div>
  );
}

/** Zahl der offenen Kontoanfragen für die Navigation, neu geladen bei jedem Seitenwechsel. */
function useOpenRequests() {
  const location = useLocation();
  const [open, setOpen] = useState(0);
  useEffect(() => {
    let active = true;
    apiFetch<AccountRequestList>('/api/Admin/AccountRequests?status=open')
      .then((r) => active && setOpen(r.open))
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, [location.pathname]);
  return open;
}
