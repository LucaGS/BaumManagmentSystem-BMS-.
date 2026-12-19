import { useState } from 'react';
import { Link } from 'react-router-dom';
import type { ActivityDay, Stats } from '../api/types';
import { BarChart, shortDay } from '../components/BarChart';
import { Card, ErrorBox, Kpi, Loading, PageHeader, Segmented, useApi } from '../components/ui';
import { bytes, money, number } from '../format';

type Metric = 'inspections' | 'activeUsers' | 'newUsers' | 'aiRequests';
const metricLabels: Record<Metric, string> = {
  inspections: 'Kontrollen',
  activeUsers: 'Aktive Nutzer',
  newUsers: 'Neue Nutzer',
  aiRequests: 'KI-Aufrufe',
};

export default function OverviewPage() {
  const [days, setDays] = useState<'30' | '90' | '365'>('30');
  const [metric, setMetric] = useState<Metric>('inspections');
  const stats = useApi<Stats>('/api/Admin/Stats');
  const activity = useApi<ActivityDay[]>(`/api/Admin/Stats/Activity?days=${days}`);
  const s = stats.data;

  return (
    <>
      <PageHeader title="Übersicht" subtitle="Nutzer, Umsatz und Nutzung auf einen Blick" />
      <ErrorBox message={stats.error} />
      {!s ? (
        stats.loading && <Loading />
      ) : (
        <>
          <div className="kpi-grid">
            <Kpi label="Nutzer" value={number(s.users.total)} hint={`+${s.users.new30Days} in 30 Tagen`} />
            <Kpi label="Aktiv (30 Tage)" value={number(s.users.active30Days)} hint={`${pct(s.users.active30Days, s.users.total)} aller Nutzer`} />
            <Kpi label="MRR" value={money(s.revenue.mrrCents)} hint={`ARR ${money(s.revenue.arrCents)}`} />
            <Kpi label="Zahlende Kunden" value={number(s.users.paying)} hint={`${s.users.trialing} in Testphase · ARPU ${money(s.revenue.arpuCents)}`} />
            <Kpi label="Offene Rechnungen" value={money(s.revenue.openInvoicesCents)} />
            <Kpi label="KI (30 Tage)" value={number(s.ai.requests30Days)} hint={`ca. ${money(s.ai.estimatedCost30DaysCents)} Kosten`} />
            <Kpi label="Über Tarifgrenze" value={number(s.users.overLimit)} tone={s.users.overLimit > 0 ? 'warn' : undefined} hint={<Link to="/users?filter=over-limit">Nutzer ansehen</Link>} />
            <Kpi label="Gesperrt" value={number(s.users.suspended)} tone={s.users.suspended > 0 ? 'danger' : undefined} />
            <Kpi
              label="Offene Kontoanfragen"
              value={number(s.users.openAccountRequests)}
              tone={s.users.openAccountRequests > 0 ? 'warn' : undefined}
              hint={<Link to="/requests">Anfragen ansehen</Link>}
            />
          </div>

          <Card
            title="Verlauf"
            actions={
              <div className="row gap">
                <Segmented label="Kennzahl" value={metric} onChange={setMetric} options={(Object.keys(metricLabels) as Metric[]).map((m) => ({ value: m, label: metricLabels[m] }))} />
                <Segmented label="Zeitraum" value={days} onChange={setDays} options={[{ value: '30', label: '30 T' }, { value: '90', label: '90 T' }, { value: '365', label: '1 J' }]} />
              </div>
            }
          >
            <ErrorBox message={activity.error} />
            {activity.data && (
              <BarChart
                title={`${metricLabels[metric]} pro Tag`}
                valueLabel={metricLabels[metric]}
                highlightLabel={metric === 'aiRequests' ? 'Fehlgeschlagen' : undefined}
                formatLabel={shortDay}
                data={activity.data.map((d) => ({ label: d.date, value: d[metric], highlight: metric === 'aiRequests' ? d.aiFailures : undefined }))}
              />
            )}
          </Card>

          <div className="grid-2">
            <Card title="Bestand">
              <dl className="facts">
                <dt>Grünflächen</dt>
                <dd>{number(s.content.greenAreas)}</dd>
                <dt>Bäume</dt>
                <dd>{number(s.content.trees)}</dd>
                <dt>davon überfällig</dt>
                <dd>{number(s.content.overdueTrees)}</dd>
                <dt>Kontrollen gesamt</dt>
                <dd>{number(s.content.inspections)}</dd>
                <dt>Kontrollen (30 Tage)</dt>
                <dd>{number(s.content.inspections30Days)}</dd>
                <dt>Fotos</dt>
                <dd>
                  {number(s.content.images)} · {bytes(s.content.storageBytes)}
                </dd>
                <dt>Aktive Kunden-Links</dt>
                <dd>{number(s.content.activeShareLinks)}</dd>
              </dl>
            </Card>
            <Card title="Nutzer nach Tarif">
              <table className="table">
                <thead>
                  <tr>
                    <th>Tarif</th>
                    <th className="num">Nutzer</th>
                    <th className="num">MRR</th>
                  </tr>
                </thead>
                <tbody>
                  {s.planDistribution.map((p) => (
                    <tr key={p.plan}>
                      <td>{p.plan}</td>
                      <td className="num">
                        <span className="meter" style={{ ['--w' as string]: `${s.users.total ? Math.round((p.users / s.users.total) * 100) : 0}%` }} />
                        {p.users}
                      </td>
                      <td className="num">{money(p.mrrCents)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </Card>
          </div>
        </>
      )}
    </>
  );
}

function pct(part: number, total: number) {
  return total > 0 ? `${Math.round((part / total) * 100)} %` : '0 %';
}
