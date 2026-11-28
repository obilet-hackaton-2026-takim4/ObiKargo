import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Banknote, Download, PackageCheck, ReceiptText, RotateCcw, ShoppingBag, TrendingUp } from 'lucide-react'
import { useState } from 'react'
import { api, getErrorMessage } from '../api/client'
import type { DailyReportRow } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { CompanySelect } from '../components/CompanySelect'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { SectionCard } from '../components/SectionCard'
import { BarChart } from '../components/ui/BarChart'
import { Field } from '../components/ui/Field'
import { Segmented } from '../components/ui/Segmented'
import { SkeletonBlock, SkeletonRows } from '../components/ui/Skeleton'
import { StatCard } from '../components/ui/StatCard'
import { Switch } from '../components/ui/Switch'
import {
  formatMoney,
  formatNumber,
  formatShortDay,
  formatWeekdayDay,
  formatWholeMoney,
  todayIso,
} from '../lib/format'

type Preset = '7' | '14' | '30' | 'custom'
type Metric = 'revenue' | 'orderCount' | 'cargoKg'

const METRICS: Record<Metric, { label: string; format: (value: number) => string }> = {
  revenue: { label: 'Ciro', format: formatWholeMoney },
  orderCount: { label: 'Sipariş', format: (v) => formatNumber(v) },
  cargoKg: { label: 'Kg', format: (v) => `${formatNumber(v)} kg` },
}

function sum(rows: DailyReportRow[], pick: (row: DailyReportRow) => number): number {
  return rows.reduce((total, row) => total + pick(row), 0)
}

function downloadCsv(rows: DailyReportRow[], from: string, to: string) {
  const header = ['Tarih', 'Sipariş', 'Ciro (TL)', 'Kg', 'Desi', 'Ek ücret (TL)', 'İade (TL)']
  const lines = rows.map((r) =>
    [r.date, r.orderCount, r.revenue.toFixed(2), r.cargoKg, r.cargoDesi, r.extraCharges.toFixed(2), r.refunds.toFixed(2)].join(';'),
  )
  // BOM so Excel opens the Turkish characters correctly; semicolons because Turkish Excel uses the comma as decimal mark.
  const blob = new Blob(['﻿' + [header.join(';'), ...lines].join('\n')], { type: 'text/csv;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = `obikargo-rapor-${from}-${to}.csv`
  link.click()
  URL.revokeObjectURL(url)
}

export function ReportsPage() {
  const { user } = useAuth()
  const [preset, setPreset] = useState<Preset>('14')
  const [customFrom, setCustomFrom] = useState(() => todayIso(-29))
  const [customTo, setCustomTo] = useState(() => todayIso())
  const [companyId, setCompanyId] = useState('')
  const [includeSimulated, setIncludeSimulated] = useState(true)
  const [metric, setMetric] = useState<Metric>('revenue')

  const from = preset === 'custom' ? customFrom : todayIso(-(Number(preset) - 1))
  const to = preset === 'custom' ? customTo : todayIso()

  const reportQuery = useQuery({
    queryKey: ['admin', 'reports', 'daily', from, to, companyId, includeSimulated],
    queryFn: ({ signal }) =>
      api.get<DailyReportRow[]>('/api/admin/reports/daily', { query: { from, to, companyId, includeSimulated }, signal }),
    placeholderData: keepPreviousData,
  })

  const rows = reportQuery.data ?? []
  const revenue = sum(rows, (r) => r.revenue)
  const orders = sum(rows, (r) => r.orderCount)

  return (
    <>
      <PageHeader
        title="Raporlar"
        description="Türkiye gününe göre sipariş, ciro ve taşınan yük. İptal edilen siparişler sayılmaz."
        actions={
          <button type="button" className="btn btn-secondary" disabled={rows.length === 0} onClick={() => downloadCsv(rows, from, to)}>
            <Download className="size-4" aria-hidden="true" /> CSV indir
          </button>
        }
      />

      <div className="card mb-6 flex flex-wrap items-end gap-4 p-4">
        <div>
          <p className="field-label">Dönem</p>
          <Segmented<Preset>
            label="Dönem"
            value={preset}
            onChange={setPreset}
            options={[
              { value: '7', label: '7 gün' },
              { value: '14', label: '14 gün' },
              { value: '30', label: '30 gün' },
              { value: 'custom', label: 'Özel' },
            ]}
          />
        </div>
        {preset === 'custom' && (
          <>
            <Field label="Başlangıç" htmlFor="report-from">
              <input id="report-from" type="date" value={customFrom} max={customTo} onChange={(e) => setCustomFrom(e.target.value)} className="field-input" />
            </Field>
            <Field label="Bitiş" htmlFor="report-to">
              <input id="report-to" type="date" value={customTo} min={customFrom} onChange={(e) => setCustomTo(e.target.value)} className="field-input" />
            </Field>
          </>
        )}
        {user?.isSiteAdmin && (
          <Field label="Firma" htmlFor="report-company" className="w-full sm:w-60">
            <CompanySelect id="report-company" value={companyId} onChange={setCompanyId} emptyLabel="Tüm firmalar" />
          </Field>
        )}
        <div className="pb-2 sm:ml-auto">
          <Switch label="Simülasyon siparişleri dahil" checked={includeSimulated} onChange={setIncludeSimulated} />
        </div>
      </div>

      {reportQuery.isError ? (
        <ErrorNotice message={getErrorMessage(reportQuery.error)} onRetry={() => void reportQuery.refetch()} />
      ) : (
        <div className="space-y-6">
          {reportQuery.isPending ? (
            <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
              {Array.from({ length: 6 }, (_, i) => (
                <SkeletonBlock key={i} className="h-28" />
              ))}
            </div>
          ) : (
            <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
              <StatCard label="Toplam ciro" value={formatMoney(revenue)} icon={Banknote} hint="Ödemeler + ek ücretler − iadeler" />
              <StatCard label="Sipariş" value={formatNumber(orders)} icon={ShoppingBag} tone="violet" hint={`Günde ortalama ${formatNumber(orders / Math.max(1, rows.length))}`} />
              <StatCard
                label="Ortalama sipariş tutarı"
                value={formatMoney(orders === 0 ? 0 : revenue / orders)}
                icon={TrendingUp}
                tone="sky"
              />
              <StatCard
                label="Taşınan yük"
                value={`${formatNumber(sum(rows, (r) => r.cargoKg))} kg`}
                icon={PackageCheck}
                tone="slate"
                hint={`${formatNumber(sum(rows, (r) => r.cargoDesi))} desi`}
              />
              <StatCard label="Ek ücret" value={formatMoney(sum(rows, (r) => r.extraCharges))} icon={ReceiptText} tone="amber" hint="Gerçek ölçüm beyandan yüksek" />
              <StatCard label="İade" value={formatMoney(sum(rows, (r) => r.refunds))} icon={RotateCcw} tone="emerald" hint="Gerçek ölçüm beyandan düşük" />
            </div>
          )}

          <SectionCard
            title={`Günlük ${METRICS[metric].label.toLocaleLowerCase('tr-TR')}`}
            actions={
              <Segmented<Metric>
                label="Grafik ölçüsü"
                value={metric}
                onChange={setMetric}
                options={(Object.keys(METRICS) as Metric[]).map((key) => ({ value: key, label: METRICS[key].label }))}
              />
            }
          >
            {rows.length > 0 ? (
              <BarChart
                label={`Günlük ${METRICS[metric].label}`}
                height={240}
                highlightLast={to === todayIso()}
                format={METRICS[metric].format}
                data={rows.map((row) => ({
                  label: formatShortDay(row.date),
                  title: formatWeekdayDay(row.date),
                  value: row[metric],
                  details:
                    metric === 'revenue'
                      ? [`${row.orderCount} sipariş`]
                      : [formatMoney(row.revenue)],
                }))}
              />
            ) : (
              <SkeletonBlock className="h-60" />
            )}
          </SectionCard>

          <SectionCard title="Gün gün" flush>
            <div className="overflow-x-auto">
              <table className="table-base">
                <thead>
                  <tr>
                    <th scope="col">Gün</th>
                    <th scope="col" className="text-right">
                      Sipariş
                    </th>
                    <th scope="col" className="text-right">
                      Ciro
                    </th>
                    <th scope="col" className="text-right">
                      Kg
                    </th>
                    <th scope="col" className="text-right">
                      Desi
                    </th>
                    <th scope="col" className="text-right">
                      Ek ücret
                    </th>
                    <th scope="col" className="text-right">
                      İade
                    </th>
                  </tr>
                </thead>
                <tbody className="tabular">
                  {reportQuery.isPending ? (
                    <SkeletonRows columns={7} rows={7} />
                  ) : (
                    [...rows].reverse().map((row) => (
                      <tr key={row.date}>
                        <td className="whitespace-nowrap font-medium text-slate-900">{formatWeekdayDay(row.date)}</td>
                        <td className="text-right">{row.orderCount}</td>
                        <td className="text-right font-medium text-slate-900">{formatMoney(row.revenue)}</td>
                        <td className="text-right">{formatNumber(row.cargoKg)}</td>
                        <td className="text-right">{formatNumber(row.cargoDesi)}</td>
                        <td className="text-right text-amber-700">{row.extraCharges ? formatMoney(row.extraCharges) : '—'}</td>
                        <td className="text-right text-emerald-700">{row.refunds ? formatMoney(row.refunds) : '—'}</td>
                      </tr>
                    ))
                  )}
                </tbody>
                {rows.length > 0 && (
                  <tfoot className="tabular border-t border-slate-200 bg-slate-50/70 text-sm font-semibold text-slate-900">
                    <tr>
                      <td className="px-4 py-3">Toplam</td>
                      <td className="px-4 py-3 text-right">{orders}</td>
                      <td className="px-4 py-3 text-right">{formatMoney(revenue)}</td>
                      <td className="px-4 py-3 text-right">{formatNumber(sum(rows, (r) => r.cargoKg))}</td>
                      <td className="px-4 py-3 text-right">{formatNumber(sum(rows, (r) => r.cargoDesi))}</td>
                      <td className="px-4 py-3 text-right">{formatMoney(sum(rows, (r) => r.extraCharges))}</td>
                      <td className="px-4 py-3 text-right">{formatMoney(sum(rows, (r) => r.refunds))}</td>
                    </tr>
                  </tfoot>
                )}
              </table>
            </div>
          </SectionCard>
        </div>
      )}
    </>
  )
}
