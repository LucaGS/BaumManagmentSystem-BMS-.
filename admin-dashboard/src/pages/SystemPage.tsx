import { useEffect, useState, type FormEvent } from 'react';
import { apiFetch } from '../api/client';
import type { DemoStatus, Setting, SystemStatus } from '../api/types';
import { Badge, Card, ErrorBox, Loading, PageHeader, useAction, useApi, type BadgeTone } from '../components/ui';
import { bytes, dateTime, number } from '../format';

const statusTone = (s: string): BadgeTone => (s === 'ok' ? 'good' : s === 'warn' || s === 'not_configured' ? 'warn' : 'danger');
const statusText: Record<string, string> = { ok: 'OK', warn: 'Hinweis', error: 'Fehler', not_configured: 'Nicht eingerichtet', down: 'Nicht erreichbar' };

export default function SystemPage() {
  const status = useApi<SystemStatus>('/api/Admin/System/Status');
  const s = status.data;

  return (
    <>
      <PageHeader
        title="Systemstatus"
        subtitle={s ? `Geprüft ${dateTime(s.checkedAt)}` : undefined}
        actions={
          <button type="button" className="btn" onClick={status.reload} disabled={status.loading}>
            Neu prüfen
          </button>
        }
      />
      <ErrorBox message={status.error} />
      {!s ? (
        status.loading && <Loading />
      ) : (
        <>
          <div className="grid-3">
            <Card title="Backend">
              <Badge tone="good">Läuft</Badge>
              <dl className="facts compact">
                <dt>Umgebung</dt>
                <dd>{s.runtime.railwayEnvironment || s.runtime.environment}</dd>
                <dt>Commit</dt>
                <dd className="mono" title={s.runtime.commitMessage}>
                  {s.runtime.commit ? s.runtime.commit.slice(0, 7) : '–'}
                </dd>
                <dt>Läuft seit</dt>
                <dd>{uptime(s.runtime.uptimeSeconds)}</dd>
                <dt>Speicher</dt>
                <dd>{number(s.runtime.memoryMb, 0)} MB</dd>
                <dt>.NET</dt>
                <dd>{s.runtime.dotnet}</dd>
              </dl>
            </Card>
            <Card title="Datenbank">
              <Badge tone={s.database.status === 'ok' ? 'good' : 'danger'}>{s.database.status === 'ok' ? 'OK' : s.database.status}</Badge>
              <dl className="facts compact">
                <dt>Antwortzeit</dt>
                <dd>{s.database.latencyMs ?? '–'} ms</dd>
                <dt>Größe</dt>
                <dd>{s.database.sizeBytes != null ? `${bytes(s.database.sizeBytes)} von ${bytes(s.database.volumeBytes)}` : '–'}</dd>
                <dt>Offene Migrationen</dt>
                <dd>{s.database.pendingMigrations.length || 'keine'}</dd>
              </dl>
              {s.database.sizeBytes != null && (
                <div className="progress" role="progressbar" aria-valuenow={Math.round((s.database.sizeBytes / s.database.volumeBytes) * 100)} aria-valuemin={0} aria-valuemax={100}>
                  <span style={{ width: `${Math.min(100, (s.database.sizeBytes / s.database.volumeBytes) * 100)}%` }} />
                </div>
              )}
            </Card>
            <Card title="KI-Dienst">
              <Badge tone={statusTone(s.aiService.status)}>{statusText[s.aiService.status] ?? s.aiService.status}</Badge>
              <dl className="facts compact">
                <dt>Antwortzeit</dt>
                <dd>{s.aiService.latencyMs != null ? `${s.aiService.latencyMs} ms` : '–'}</dd>
              </dl>
              <p className="muted small mono wrap">{s.aiService.detail}</p>
            </Card>
          </div>
          <Card title="Konfiguration">
            <ul className="checks">
              {s.checks.map((c) => (
                <li key={c.name}>
                  <Badge tone={statusTone(c.status)}>{statusText[c.status]}</Badge>
                  <strong>{c.name}</strong>
                  <span className="muted">{c.detail}</span>
                </li>
              ))}
            </ul>
          </Card>
          <Card title="Datensätze">
            <div className="counts">
              {Object.entries(s.counts).map(([k, v]) => (
                <div key={k}>
                  <strong>{number(v)}</strong>
                  <span className="muted small">{countLabels[k] ?? k}</span>
                </div>
              ))}
            </div>
          </Card>
        </>
      )}
      <DemoCard />
      <SettingsCard />
    </>
  );
}

function SettingsCard() {
  const { data, error } = useApi<Setting[]>('/api/Admin/System/Settings');
  const action = useAction();
  const [values, setValues] = useState<Record<string, string>>({});
  const [saved, setSaved] = useState(false);

  useEffect(() => {
    if (data) setValues(Object.fromEntries(data.map((s) => [s.key, s.value])));
  }, [data]);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setSaved(false);
    if (await action.run(() => apiFetch('/api/Admin/System/Settings', { method: 'PUT', json: values }))) setSaved(true);
  };

  return (
    <Card title="Einstellungen">
      <ErrorBox message={error ?? action.error} />
      {data && (
        <form className="form-grid" onSubmit={submit}>
          {data.map((s) =>
            switchKeys.has(s.key) ? (
              <label key={s.key} className="field">
                <span>{s.description.replace(/ \(1 = an, 0 = aus\)/, '')}</span>
                <span className="row gap">
                  <input
                    type="checkbox"
                    checked={values[s.key] === '1'}
                    onChange={(e) => setValues({ ...values, [s.key]: e.target.checked ? '1' : '0' })}
                  />
                  {values[s.key] === '1' ? 'An' : 'Aus'}
                </span>
                <small className="muted">Standard: {s.defaultValue === '1' ? 'an' : 'aus'}</small>
              </label>
            ) : (
              <label key={s.key} className="field">
                <span>{s.description}</span>
                <input value={values[s.key] ?? ''} onChange={(e) => setValues({ ...values, [s.key]: e.target.value })} />
                <small className="muted">Standard: {s.defaultValue}</small>
              </label>
            ),
          )}
          <div className="row gap span-2">
            <button className="btn btn-primary" disabled={action.busy}>
              Speichern
            </button>
            {saved && <span className="muted">Gespeichert.</span>}
          </div>
        </form>
      )}
    </Card>
  );
}

/** Einstellungen, die nur an oder aus sein können (Backend: SystemSettingsService.SwitchKeys). */
const switchKeys = new Set(['auth.selfSignupEnabled', 'demo.enabled']);

/** Demo-Konto: Zustand, nächstes Zurücksetzen und Knopf zum sofortigen Zurücksetzen. */
function DemoCard() {
  const { data, error, reload } = useApi<DemoStatus>('/api/Admin/Demo');
  const action = useAction();
  const reset = async () => {
    if (!window.confirm('Demo-Konto jetzt zurücksetzen? Alles, was Besucher angelegt haben, wird gelöscht und die Beispieldaten neu eingespielt.')) return;
    if (await action.run(() => apiFetch('/api/Admin/Demo/Reset', { method: 'POST' }))) reload();
  };
  return (
    <Card
      title="Demo-Konto"
      actions={
        <button type="button" className="btn small" onClick={reset} disabled={action.busy || !data?.enabled}>
          Jetzt zurücksetzen
        </button>
      }
    >
      <ErrorBox message={error ?? action.error ?? data?.problem ?? null} />
      {data && (
        <>
          <Badge tone={data.available ? 'good' : data.enabled ? 'danger' : 'neutral'}>{data.available ? 'Aktiv' : data.enabled ? 'Problem' : 'Abgeschaltet'}</Badge>
          <dl className="facts compact">
            <dt>Zuletzt zurückgesetzt</dt>
            <dd>{dateTime(data.lastResetAt)}</dd>
            <dt>Nächstes Zurücksetzen</dt>
            <dd>{data.enabled ? `${dateTime(data.nextResetAt)} (alle ${data.resetHours} Std)` : '–'}</dd>
            {data.counts && (
              <>
                <dt>Inhalt</dt>
                <dd>
                  {number(data.counts.greenAreas)} Grünflächen · {number(data.counts.trees)} Bäume · {number(data.counts.inspections)} Kontrollen · {number(data.counts.images)} Fotos
                </dd>
                <dt>Letzter Besuch</dt>
                <dd>{dateTime(data.counts.lastLoginAt)}</dd>
                <dt>KI (24 Std)</dt>
                <dd>
                  {number(data.counts.aiRequestsLast24h)} von {number(data.maxAiRequestsPerDay)}
                </dd>
              </>
            )}
          </dl>
          <p className="muted small">Besucher melden sich ohne Passwort über „Demo ausprobieren“ an und teilen sich dieses Konto. An- und abschalten und den Takt änderst du unten in den Einstellungen.</p>
        </>
      )}
    </Card>
  );
}

const countLabels: Record<string, string> = {
  users: 'Nutzer',
  greenAreas: 'Grünflächen',
  trees: 'Bäume',
  inspections: 'Kontrollen',
  images: 'Fotos',
  shareLinks: 'Kunden-Links',
  aiUsageEvents: 'KI-Aufrufe',
  invoices: 'Rechnungen',
};

function uptime(seconds: number) {
  const d = Math.floor(seconds / 86400);
  const h = Math.floor((seconds % 86400) / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  return d > 0 ? `${d} T ${h} Std` : h > 0 ? `${h} Std ${m} Min` : `${m} Min`;
}
