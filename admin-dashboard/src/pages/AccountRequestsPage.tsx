import { useState, type FormEvent } from 'react';
import { apiFetch } from '../api/client';
import type { AccountRequest, AccountRequestList, CreatedAccount, PlanRow } from '../api/types';
import { Credentials } from '../components/Credentials';
import { Badge, Card, Drawer, Empty, ErrorBox, Field, Loading, PageHeader, useAction, useApi, type BadgeTone } from '../components/ui';
import { dateTime, relative } from '../format';

const filters = [
  { value: 'open', label: 'Offen' },
  { value: 'approved', label: 'Angelegt' },
  { value: 'rejected', label: 'Abgelehnt' },
  { value: 'all', label: 'Alle' },
];

const statusLabel: Record<string, string> = { open: 'Offen', approved: 'Konto angelegt', rejected: 'Abgelehnt' };
const statusTone: Record<string, BadgeTone> = { open: 'accent', approved: 'good', rejected: 'neutral' };

/** Vorschlag für den Benutzernamen: Teil der E-Mail vor dem @, nur einfache Zeichen. */
export function suggestUsername(email: string) {
  return (email.split('@')[0] ?? '')
    .toLowerCase()
    .normalize('NFKD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9._-]+/g, '')
    .slice(0, 40);
}

export default function AccountRequestsPage() {
  const [filter, setFilter] = useState('open');
  const { data, error, loading, reload } = useApi<AccountRequestList>(`/api/Admin/AccountRequests?status=${filter}`);
  const [selected, setSelected] = useState<AccountRequest | null>(null);

  return (
    <>
      <PageHeader title="Kontoanfragen" subtitle="Interessenten fragen in der App ein Konto an. Hier legst du es für sie an." />
      <div className="toolbar">
        <div className="chips" role="group" aria-label="Filter">
          {filters.map((f) => (
            <button key={f.value} type="button" className={`chip ${filter === f.value ? 'active' : ''}`} aria-pressed={filter === f.value} onClick={() => setFilter(f.value)}>
              {f.label}
              {f.value === 'open' && data ? ` (${data.open})` : ''}
            </button>
          ))}
        </div>
      </div>
      <ErrorBox message={error} />
      <Card>
        {loading && !data ? (
          <Loading />
        ) : !data?.items.length ? (
          <Empty>{filter === 'open' ? 'Keine offenen Anfragen.' : 'Keine Anfragen gefunden.'}</Empty>
        ) : (
          <div className="request-list">
            {data.items.map((r) => (
              <article key={r.id} className="request">
                <div className="request-head">
                  <div>
                    <strong>{r.name}</strong>
                    {r.company && <span className="muted"> · {r.company}</span>}
                    <div className="small">
                      <a href={`mailto:${r.email}`}>{r.email}</a>
                      {r.phone && <span className="muted"> · {r.phone}</span>}
                    </div>
                  </div>
                  <div className="row gap">
                    <Badge tone={statusTone[r.status] ?? 'neutral'}>{statusLabel[r.status] ?? r.status}</Badge>
                    <span className="muted small" title={dateTime(r.createdAt)}>
                      {relative(r.createdAt)}
                    </span>
                  </div>
                </div>
                {r.message && <p className="request-message">{r.message}</p>}
                {r.status !== 'open' && (
                  <span className="muted small">
                    {r.status === 'approved' ? `Konto #${r.createdUserId} angelegt` : 'Abgelehnt'} von {r.handledBy || 'Admin'} am {dateTime(r.handledAt)}
                    {r.note ? ` · ${r.note}` : ''}
                  </span>
                )}
                {r.status === 'open' && (
                  <div className="row gap">
                    <button type="button" className="btn btn-primary small" onClick={() => setSelected(r)}>
                      Konto anlegen …
                    </button>
                  </div>
                )}
              </article>
            ))}
          </div>
        )}
      </Card>
      {selected && (
        <ApproveDrawer
          request={selected}
          onClose={() => {
            setSelected(null);
            reload();
          }}
        />
      )}
    </>
  );
}

function ApproveDrawer({ request, onClose }: { request: AccountRequest; onClose: () => void }) {
  const plans = useApi<PlanRow[]>('/api/Admin/Plans');
  const action = useAction();
  const [username, setUsername] = useState(suggestUsername(request.email));
  const [email, setEmail] = useState(request.email);
  const [planId, setPlanId] = useState('');
  const [trial, setTrial] = useState(true);
  const [note, setNote] = useState('');
  const [created, setCreated] = useState<CreatedAccount | null>(null);
  const [rejected, setRejected] = useState(false);

  const approve = async (e: FormEvent) => {
    e.preventDefault();
    await action.run(async () => {
      const body = { username, email, planId: planId ? Number(planId) : null, trial: Boolean(planId) && trial };
      setCreated(await apiFetch<CreatedAccount>(`/api/Admin/AccountRequests/${request.id}/Approve`, { method: 'POST', json: body }));
    });
  };

  const reject = async () => {
    if (!window.confirm(`Anfrage von ${request.name} ablehnen?`)) return;
    if (await action.run(() => apiFetch(`/api/Admin/AccountRequests/${request.id}/Reject`, { method: 'POST', json: { note } }))) setRejected(true);
  };

  const done = created || rejected;

  return (
    <Drawer
      title={`Anfrage von ${request.name}`}
      onClose={onClose}
      footer={
        done ? (
          <button type="button" className="btn btn-primary" onClick={onClose}>
            Fertig
          </button>
        ) : (
          <>
            <button type="button" className="btn btn-danger-ghost" onClick={reject} disabled={action.busy}>
              Ablehnen
            </button>
            <button type="submit" form="approve-form" className="btn btn-primary" disabled={action.busy || username.trim().length < 3}>
              Konto anlegen
            </button>
          </>
        )
      }
    >
      <ErrorBox message={action.error} />
      {created ? (
        <Credentials account={created} name={request.name} />
      ) : rejected ? (
        <p>Die Anfrage ist als abgelehnt markiert. Es wurde keine Nachricht verschickt.</p>
      ) : (
        <form id="approve-form" className="stack" onSubmit={approve}>
          <dl className="facts compact">
            <dt>Name</dt>
            <dd>{request.name}</dd>
            {request.company && (
              <>
                <dt>Firma</dt>
                <dd>{request.company}</dd>
              </>
            )}
            <dt>Angefragt</dt>
            <dd>{dateTime(request.createdAt)}</dd>
          </dl>
          {request.message && <p className="request-message muted">{request.message}</p>}
          <Field label="Benutzername" hint="Damit meldet sich die Person an. Mindestens 3 Zeichen, keine Leerzeichen.">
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
          <p className="muted small">Das Passwort erzeugt das System. Du siehst es nach dem Anlegen einmal und kannst es per Mail schicken.</p>
          <Field label="Notiz bei Ablehnung (optional, nur intern)">
            <input value={note} onChange={(e) => setNote(e.target.value)} />
          </Field>
        </form>
      )}
    </Drawer>
  );
}
