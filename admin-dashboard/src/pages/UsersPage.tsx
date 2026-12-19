import { useMemo, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router-dom';
import { apiFetch, downloadFile } from '../api/client';
import type { CreatedAccount, PlanRow, UserRow } from '../api/types';
import { Credentials } from '../components/Credentials';
import { Badge, Card, Drawer, Empty, ErrorBox, Field, Loading, PageHeader, useAction, useApi } from '../components/ui';
import { bytes, label, limit, money, number, relative } from '../format';
import { UserDrawer } from './UserDrawer';

const filters = [
  { value: '', label: 'Alle' },
  { value: 'paying', label: 'Zahlend' },
  { value: 'trialing', label: 'Testphase' },
  { value: 'over-limit', label: 'Über Grenze' },
  { value: 'inactive', label: 'Inaktiv (60 T)' },
  { value: 'suspended', label: 'Gesperrt' },
  { value: 'admins', label: 'Admins' },
  { value: 'demo', label: 'Demo' },
];

export default function UsersPage() {
  const [params, setParams] = useSearchParams();
  const filter = params.get('filter') ?? '';
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState<number | null>(null);
  const [creating, setCreating] = useState(false);
  const { data, error, loading, reload } = useApi<UserRow[]>(`/api/Admin/Users?filter=${encodeURIComponent(filter)}`);
  const exportAction = useAction();

  const rows = useMemo(() => {
    const term = search.trim().toLowerCase();
    if (!data || !term) return data ?? [];
    return data.filter((u) => u.username.toLowerCase().includes(term) || u.email.toLowerCase().includes(term) || String(u.id) === term);
  }, [data, search]);

  return (
    <>
      <PageHeader
        title="Nutzer"
        subtitle="Konten, Tarife, Nutzung und Grenzen"
        actions={
          <>
          <button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
            Konto anlegen
          </button>
          <button type="button" className="btn" disabled={exportAction.busy} onClick={() => exportAction.run(() => downloadFile('/api/Admin/Users/Export', 'bms-nutzer.csv'))}>
            CSV exportieren
          </button>
          </>
        }
      />
      <div className="toolbar">
        <input type="search" placeholder="Name, E-Mail oder ID suchen" value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Nutzer suchen" />
        <div className="chips" role="group" aria-label="Filter">
          {filters.map((f) => (
            <button
              key={f.value}
              type="button"
              className={`chip ${filter === f.value ? 'active' : ''}`}
              aria-pressed={filter === f.value}
              onClick={() => setParams(f.value ? { filter: f.value } : {})}
            >
              {f.label}
            </button>
          ))}
        </div>
      </div>
      <ErrorBox message={error ?? exportAction.error} />
      <Card>
        {loading && !data ? (
          <Loading />
        ) : !rows.length ? (
          <Empty>Keine Nutzer gefunden.</Empty>
        ) : (
          <div className="table-scroll">
            <table className="table hover">
              <thead>
                <tr>
                  <th>Nutzer</th>
                  <th>Tarif</th>
                  <th className="num">MRR</th>
                  <th className="num">Bäume</th>
                  <th className="num">Kontrollen</th>
                  <th className="num">Speicher</th>
                  <th className="num">KI (Monat)</th>
                  <th>Zuletzt aktiv</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((u) => (
                  <tr key={u.id} onClick={() => setSelected(u.id)} tabIndex={0} onKeyDown={(e) => e.key === 'Enter' && setSelected(u.id)}>
                    <td>
                      <div className="user-cell">
                        <strong>{u.username}</strong>
                        {u.role === 'Admin' && <Badge tone="accent">Admin</Badge>}
                        {u.isDemo && <Badge>Demo</Badge>}
                        {u.isSuspended && <Badge tone="danger">Gesperrt</Badge>}
                        {u.overLimit.length > 0 && <Badge tone="warn">Über Grenze</Badge>}
                      </div>
                      <span className="muted small">
                        #{u.id} · {u.email || 'ohne E-Mail'}
                      </span>
                    </td>
                    <td>
                      {u.planName}
                      <div className="muted small">{label(u.subscriptionStatus)}</div>
                    </td>
                    <td className="num">{u.monthlyRevenueCents ? money(u.monthlyRevenueCents) : '–'}</td>
                    <td className="num">
                      {number(u.trees)}
                      <div className="muted small">von {limit(u.limits.maxTrees)}</div>
                    </td>
                    <td className="num">{number(u.inspections)}</td>
                    <td className="num">{bytes(u.storageBytes)}</td>
                    <td className="num">
                      {number(u.aiRequestsThisMonth)}
                      <div className="muted small">von {limit(u.limits.maxAiRequestsPerMonth)}</div>
                    </td>
                    <td className="nowrap">{relative(u.lastActivityAt)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
      {selected != null && (
        <UserDrawer
          userId={selected}
          onClose={() => setSelected(null)}
          onChanged={reload}
        />
      )}
      {creating && (
        <CreateUserDrawer
          onClose={() => {
            setCreating(false);
            reload();
          }}
        />
      )}
    </>
  );
}

/** Konto direkt anlegen, z. B. für jemanden, der per Telefon angefragt hat. */
function CreateUserDrawer({ onClose }: { onClose: () => void }) {
  const plans = useApi<PlanRow[]>('/api/Admin/Plans');
  const action = useAction();
  const [username, setUsername] = useState('');
  const [email, setEmail] = useState('');
  const [planId, setPlanId] = useState('');
  const [trial, setTrial] = useState(true);
  const [created, setCreated] = useState<CreatedAccount | null>(null);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    await action.run(async () => {
      const body = { username, email, planId: planId ? Number(planId) : null, trial: Boolean(planId) && trial };
      setCreated(await apiFetch<CreatedAccount>('/api/Admin/Users', { method: 'POST', json: body }));
    });
  };

  return (
    <Drawer
      title="Konto anlegen"
      onClose={onClose}
      footer={
        created ? (
          <button type="button" className="btn btn-primary" onClick={onClose}>
            Fertig
          </button>
        ) : (
          <button type="submit" form="create-user-form" className="btn btn-primary" disabled={action.busy || username.trim().length < 3}>
            Konto anlegen
          </button>
        )
      }
    >
      <ErrorBox message={action.error} />
      {created ? (
        <Credentials account={created} />
      ) : (
        <form id="create-user-form" className="stack" onSubmit={submit}>
          <Field label="Benutzername" hint="Mindestens 3 Zeichen, keine Leerzeichen.">
            <input value={username} onChange={(e) => setUsername(e.target.value)} required minLength={3} autoComplete="off" />
          </Field>
          <Field label="E-Mail">
            <input type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
          </Field>
          <Field label="Tarif" hint="Ohne Auswahl gilt der Standardtarif.">
            <select value={planId} onChange={(e) => setPlanId(e.target.value)}>
              <option value="">Standardtarif</option>
              {plans.data
                ?.filter((p) => p.plan.isActive)
                .map(({ plan }) => (
                  <option key={plan.id} value={plan.id}>
                    {plan.name}
                  </option>
                ))}
            </select>
          </Field>
          {planId && (
            <label className="row gap">
              <input type="checkbox" checked={trial} onChange={(e) => setTrial(e.target.checked)} />
              Mit Testphase starten
            </label>
          )}
          <p className="muted small">Das Passwort erzeugt das System. Du siehst es nach dem Anlegen einmal.</p>
        </form>
      )}
    </Drawer>
  );
}
