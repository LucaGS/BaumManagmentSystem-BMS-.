import { useState, type FormEvent } from 'react';
import { apiFetch } from '../api/client';
import type { CreatedAccount, PlanRow, UserDetail } from '../api/types';
import { Credentials } from '../components/Credentials';
import { BarChart, shortMonth } from '../components/BarChart';
import { Badge, Drawer, ErrorBox, Field, Loading, useAction, useApi } from '../components/ui';
import { bytes, date, dateTime, fromDateInput, label, limit, money, number, optionalInt, toDateInput } from '../format';

interface Props {
  userId: number;
  onClose: () => void;
  onChanged: () => void;
}

export function UserDrawer({ userId, onClose, onChanged }: Props) {
  const detail = useApi<UserDetail>(`/api/Admin/Users/${userId}`);
  const plans = useApi<PlanRow[]>('/api/Admin/Plans');
  const action = useAction();
  const [reason, setReason] = useState('');
  const [newPassword, setNewPassword] = useState<CreatedAccount | null>(null);
  const d = detail.data;
  const u = d?.user;

  const after = async (fn: () => Promise<unknown>) => {
    if (await action.run(fn)) {
      detail.reload();
      onChanged();
    }
  };

  return (
    <Drawer title={u ? u.username : 'Nutzer'} onClose={onClose}>
      <ErrorBox message={detail.error ?? action.error} />
      {!d || !u ? (
        <Loading />
      ) : (
        <>
          <div className="row gap wrap">
            <Badge tone={u.role === 'Admin' ? 'accent' : 'neutral'}>{u.role}</Badge>
            <Badge>{u.planName}</Badge>
            <Badge tone={u.subscriptionStatus === 'active' ? 'good' : u.subscriptionStatus === 'past_due' ? 'warn' : 'neutral'}>{label(u.subscriptionStatus)}</Badge>
            {u.isSuspended && <Badge tone="danger">Gesperrt</Badge>}
            {u.isDemo && <Badge>Demo-Konto</Badge>}
          </div>
          {u.isDemo && (
            <p className="muted small">
              Gemeinsames Demo-Konto für Besucher. Kein Passwort, keine Kontoverwaltung. Die Daten werden regelmäßig zurückgesetzt (Systemstatus → Demo-Konto).
            </p>
          )}

          <dl className="facts">
            <dt>ID</dt>
            <dd>#{u.id}</dd>
            <dt>E-Mail</dt>
            <dd>{u.email || '–'}</dd>
            <dt>Registriert</dt>
            <dd>{date(u.createdAt)}</dd>
            <dt>Letzter Login</dt>
            <dd>{dateTime(u.lastLoginAt)}</dd>
            <dt>Grünflächen</dt>
            <dd>
              {number(u.greenAreas)} / {limit(u.limits.maxGreenAreas)}
            </dd>
            <dt>Bäume</dt>
            <dd>
              {number(u.trees)} / {limit(u.limits.maxTrees)}
            </dd>
            <dt>Kontrollen</dt>
            <dd>{number(u.inspections)}</dd>
            <dt>Fotos</dt>
            <dd>
              {number(u.images)} · {bytes(u.storageBytes)} / {u.limits.maxStorageMb == null ? 'unbegrenzt' : `${number(u.limits.maxStorageMb)} MB`}
            </dd>
            <dt>KI diesen Monat</dt>
            <dd>
              {number(u.aiRequestsThisMonth)} / {limit(u.limits.maxAiRequestsPerMonth)}
            </dd>
            <dt>Aktive Kunden-Links</dt>
            <dd>{number(u.activeShareLinks)}</dd>
          </dl>

          <h3>Aktivität (12 Monate)</h3>
          <BarChart title="Kontrollen pro Monat" valueLabel="Kontrollen" height={120} formatLabel={shortMonth} data={d.monthly.map((m) => ({ label: m.month, value: m.inspections }))} />

          <h3>Abo und Grenzen</h3>
          {plans.data && (
            <SubscriptionForm
              key={d.subscription?.id ?? 'new'}
              detail={d}
              plans={plans.data}
              busy={action.busy}
              onSave={(body) => after(() => apiFetch(`/api/Admin/Users/${userId}/Subscription`, { method: 'PUT', json: body }))}
              onDelete={() => window.confirm('Abo entfernen? Der Nutzer fällt auf den Standardtarif zurück.') && after(() => apiFetch(`/api/Admin/Users/${userId}/Subscription`, { method: 'DELETE' }))}
            />
          )}

          {d.invoices.length > 0 && (
            <>
              <h3>Rechnungen</h3>
              <table className="table compact">
                <tbody>
                  {d.invoices.map((i) => (
                    <tr key={i.id}>
                      <td className="mono">{i.number}</td>
                      <td>{date(i.issuedAt)}</td>
                      <td className="num">{money(i.amountCents, i.currency)}</td>
                      <td>
                        <Badge tone={i.status === 'paid' ? 'good' : i.status === 'open' ? 'warn' : 'neutral'}>{label(i.status)}</Badge>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </>
          )}

          <h3>Zugang</h3>
          <div className="stack">
            {!u.isDemo && (
              <div className="row between">
                <span>Passwort vergessen?</span>
                <button
                  type="button"
                  className="btn small"
                  disabled={action.busy}
                  onClick={() =>
                    window.confirm(`Neues Passwort für ${u.username} erzeugen? Das alte Passwort gilt danach nicht mehr.`) &&
                    action.run(async () => setNewPassword(await apiFetch<CreatedAccount>(`/api/Admin/Users/${userId}/ResetPassword`, { method: 'POST' })))
                  }
                >
                  Neues Passwort erzeugen
                </button>
              </div>
            )}
            {newPassword && <Credentials account={newPassword} isReset />}
            {!u.isDemo && (
            <div className="row between">
              <span>
                Rolle: <strong>{u.role}</strong>
              </span>
              <button
                type="button"
                className="btn small"
                disabled={action.busy}
                onClick={() => {
                  const role = u.role === 'Admin' ? 'User' : 'Admin';
                  if (window.confirm(role === 'Admin' ? `${u.username} zum Admin machen? Das Konto bekommt vollen Zugriff auf dieses Dashboard.` : `${u.username} die Admin-Rolle entziehen?`))
                    after(() => apiFetch(`/api/Admin/Users/${userId}/Role`, { method: 'PUT', json: { role } }));
                }}
              >
                {u.role === 'Admin' ? 'Admin-Rolle entziehen' : 'Zum Admin machen'}
              </button>
            </div>
            )}
            {u.isSuspended ? (
              <div className="row between">
                <span>Gesperrt{u.suspendedReason ? `: ${u.suspendedReason}` : ''}</span>
                <button type="button" className="btn small" disabled={action.busy} onClick={() => after(() => apiFetch(`/api/Admin/Users/${userId}/Unsuspend`, { method: 'POST' }))}>
                  Entsperren
                </button>
              </div>
            ) : (
              <div className="row gap">
                <input placeholder="Grund (optional)" value={reason} onChange={(e) => setReason(e.target.value)} aria-label="Grund der Sperre" />
                <button
                  type="button"
                  className="btn btn-danger small"
                  disabled={action.busy}
                  onClick={() => window.confirm(`${u.username} sperren? Anmeldung und App sind sofort blockiert.`) && after(() => apiFetch(`/api/Admin/Users/${userId}/Suspend`, { method: 'POST', json: { reason } }))}
                >
                  Sperren
                </button>
              </div>
            )}
          </div>
        </>
      )}
    </Drawer>
  );
}

interface FormProps {
  detail: UserDetail;
  plans: PlanRow[];
  busy: boolean;
  onSave: (body: unknown) => void;
  onDelete: () => void;
}

function SubscriptionForm({ detail, plans, busy, onSave, onDelete }: FormProps) {
  const s = detail.subscription;
  const [planId, setPlanId] = useState(String(s?.planId ?? detail.user.planId ?? plans[0]?.plan.id ?? ''));
  const [status, setStatus] = useState(s?.status ?? 'active');
  const [interval, setInterval] = useState(s?.billingInterval ?? 'monthly');
  const [discount, setDiscount] = useState(String(s?.discountPercent ?? 0));
  const [trialEnds, setTrialEnds] = useState(toDateInput(s?.trialEndsAt));
  const [periodEnd, setPeriodEnd] = useState(toDateInput(s?.currentPeriodEnd));
  const [maxTrees, setMaxTrees] = useState(s?.maxTreesOverride?.toString() ?? '');
  const [maxAreas, setMaxAreas] = useState(s?.maxGreenAreasOverride?.toString() ?? '');
  const [maxAi, setMaxAi] = useState(s?.maxAiRequestsPerMonthOverride?.toString() ?? '');
  const [maxStorage, setMaxStorage] = useState(s?.maxStorageMbOverride?.toString() ?? '');
  const [notes, setNotes] = useState(s?.notes ?? '');

  const plan = plans.find((p) => String(p.plan.id) === planId)?.plan;

  const submit = (e: FormEvent) => {
    e.preventDefault();
    onSave({
      planId: Number(planId),
      status,
      billingInterval: interval,
      discountPercent: Number(discount) || 0,
      trialEndsAt: fromDateInput(trialEnds),
      currentPeriodEnd: fromDateInput(periodEnd),
      maxTreesOverride: optionalInt(maxTrees),
      maxGreenAreasOverride: optionalInt(maxAreas),
      maxAiRequestsPerMonthOverride: optionalInt(maxAi),
      maxStorageMbOverride: optionalInt(maxStorage),
      notes,
    });
  };

  return (
    <form className="form-grid" onSubmit={submit}>
      <Field label="Tarif">
        <select value={planId} onChange={(e) => setPlanId(e.target.value)}>
          {plans.map((p) => (
            <option key={p.plan.id} value={p.plan.id}>
              {p.plan.name} ({money(p.plan.priceMonthlyCents)}/Monat)
            </option>
          ))}
        </select>
      </Field>
      <Field label="Status">
        <select value={status} onChange={(e) => setStatus(e.target.value)}>
          {['trialing', 'active', 'past_due', 'canceled'].map((v) => (
            <option key={v} value={v}>
              {label(v)}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Abrechnung">
        <select value={interval} onChange={(e) => setInterval(e.target.value)}>
          <option value="monthly">monatlich</option>
          <option value="yearly">jährlich</option>
        </select>
      </Field>
      <Field label="Rabatt %">
        <input type="number" min={0} max={100} value={discount} onChange={(e) => setDiscount(e.target.value)} />
      </Field>
      <Field label="Testphase bis" hint="Leer lassen: Standardlänge aus den Einstellungen">
        <input type="date" value={trialEnds} onChange={(e) => setTrialEnds(e.target.value)} />
      </Field>
      <Field label="Bezahlt bis">
        <input type="date" value={periodEnd} onChange={(e) => setPeriodEnd(e.target.value)} />
      </Field>
      <p className="muted small span-2">Eigene Grenzen für diesen Nutzer. Leer = Wert aus dem Tarif.</p>
      <Field label={`Max. Bäume (Tarif: ${limit(plan?.maxTrees)})`}>
        <input type="number" min={0} value={maxTrees} onChange={(e) => setMaxTrees(e.target.value)} />
      </Field>
      <Field label={`Max. Grünflächen (Tarif: ${limit(plan?.maxGreenAreas)})`}>
        <input type="number" min={0} value={maxAreas} onChange={(e) => setMaxAreas(e.target.value)} />
      </Field>
      <Field label={`KI pro Monat (Tarif: ${limit(plan?.maxAiRequestsPerMonth)})`}>
        <input type="number" min={0} value={maxAi} onChange={(e) => setMaxAi(e.target.value)} />
      </Field>
      <Field label={`Speicher MB (Tarif: ${limit(plan?.maxStorageMb)})`}>
        <input type="number" min={0} value={maxStorage} onChange={(e) => setMaxStorage(e.target.value)} />
      </Field>
      <Field label="Notizen">
        <textarea rows={2} value={notes} onChange={(e) => setNotes(e.target.value)} />
      </Field>
      <div className="row gap span-2">
        <button className="btn btn-primary" disabled={busy}>
          {s ? 'Abo speichern' : 'Abo anlegen'}
        </button>
        {s && (
          <button type="button" className="btn btn-danger-ghost" disabled={busy} onClick={onDelete}>
            Abo entfernen
          </button>
        )}
      </div>
    </form>
  );
}
