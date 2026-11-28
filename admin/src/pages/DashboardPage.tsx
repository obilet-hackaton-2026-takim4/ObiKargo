import { useQuery } from '@tanstack/react-query'
import {
  ArrowRight,
  Banknote,
  CircleCheck,
  Inbox,
  LifeBuoy,
  PackageCheck,
  PackageOpen,
  Plus,
  Route,
  Scale,
  Truck,
  type LucideIcon,
} from 'lucide-react'
import { Link } from 'react-router'
import { api, getErrorMessage } from '../api/client'
import type { DashboardSummary } from '../api/types'
import { Permissions } from '../auth/permissions'
import { useAuth } from '../auth/useAuth'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { SectionCard } from '../components/SectionCard'
import { BarChart } from '../components/ui/BarChart'
import { SkeletonBlock } from '../components/ui/Skeleton'
import { StatCard } from '../components/ui/StatCard'
import {
  formatMoney,
  formatNumber,
  formatShortDay,
  formatWeekdayDay,
  formatWholeMoney,
} from '../lib/format'

function greeting(): string {
  const hour = Number(new Intl.DateTimeFormat('tr-TR', { timeZone: 'Europe/Istanbul', hour: 'numeric', hour12: false }).format(new Date()))
  if (hour < 6) return 'İyi geceler'
  if (hour < 12) return 'Günaydın'
  if (hour < 18) return 'İyi günler'
  return 'İyi akşamlar'
}

interface PipelineStep {
  label: string
  count: number
  icon: LucideIcon
  color: string
  status: string
}

export function DashboardPage() {
  const { user, hasPermission } = useAuth()

  const summaryQuery = useQuery({
    queryKey: ['admin', 'dashboard'],
    queryFn: ({ signal }) => api.get<DashboardSummary>('/api/admin/dashboard', { signal }),
    refetchInterval: 60_000,
  })

  const organization = user?.isSiteAdmin ? 'Tüm firmalar' : user?.companyName

  const actions = (
    <>
      {hasPermission(Permissions.ShipmentsMeasure) && (
        <Link to="/kargolar?durum=Paid" className="btn btn-secondary">
          <Scale className="size-4" aria-hidden="true" />
          Kargo kabul
        </Link>
      )}
      {hasPermission(Permissions.TripsManage) && (
        <Link to="/seferler/yeni" className="btn btn-primary">
          <Plus className="size-4" aria-hidden="true" />
          Yeni sefer
        </Link>
      )}
    </>
  )

  return (
    <>
      <PageHeader
        title={`${greeting()}, ${user?.fullName ?? ''}`}
        description={organization ? `${organization} için bugünün özeti` : 'Bugünün özeti'}
        actions={actions}
      />

      {summaryQuery.isError ? (
        <ErrorNotice message={getErrorMessage(summaryQuery.error)} onRetry={() => void summaryQuery.refetch()} />
      ) : summaryQuery.isPending ? (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          {Array.from({ length: 4 }, (_, i) => (
            <SkeletonBlock key={i} className="h-28" />
          ))}
          <SkeletonBlock className="h-72 sm:col-span-2 xl:col-span-3" />
          <SkeletonBlock className="h-72" />
        </div>
      ) : (
        <DashboardBody summary={summaryQuery.data} />
      )}
    </>
  )
}

function DashboardBody({ summary }: { summary: DashboardSummary }) {
  const days = summary.last7Days ?? null
  const todayRow = days?.[days.length - 1]
  const weekRevenue = days?.reduce((sum, row) => sum + row.revenue, 0) ?? 0
  const weekOrders = days?.reduce((sum, row) => sum + row.orderCount, 0) ?? 0
  const shipments = summary.shipments
  const trips = summary.trips

  const pipeline: PipelineStep[] = shipments
    ? [
        { label: 'Teslim bekleniyor', count: shipments.awaitingDropOff, icon: PackageOpen, color: 'bg-amber-500', status: 'Paid' },
        { label: 'Teslim alındı', count: shipments.accepted, icon: PackageCheck, color: 'bg-sky-500', status: 'Accepted' },
        { label: 'Yolda', count: shipments.inTransit, icon: Truck, color: 'bg-brand-600', status: 'InTransit' },
        { label: 'Teslime hazır', count: shipments.readyForPickup, icon: Inbox, color: 'bg-violet-500', status: 'ReadyForPickup' },
      ]
    : []
  const pipelineTotal = pipeline.reduce((sum, step) => sum + step.count, 0)

  return (
    <div className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {todayRow && (
          <StatCard
            label="Bugünkü ciro"
            value={formatMoney(todayRow.revenue)}
            icon={Banknote}
            hint={`${todayRow.orderCount} sipariş · ${formatNumber(todayRow.cargoKg)} kg`}
            to="/raporlar"
          />
        )}
        {shipments && (
          <StatCard
            label="Teslim bekleyen kargo"
            value={shipments.awaitingDropOff}
            icon={Scale}
            tone="amber"
            hint="Gişede ölçüm bekliyor"
            to="/kargolar?durum=Paid"
          />
        )}
        {shipments && (
          <StatCard
            label="Yoldaki kargo"
            value={shipments.inTransit}
            icon={Truck}
            tone="sky"
            hint={`${shipments.readyForPickup} kargo teslime hazır`}
            to="/kargolar?durum=InTransit"
          />
        )}
        {trips && (
          <StatCard
            label="Bugünkü seferler"
            value={trips.todayDepartures}
            icon={Route}
            tone="violet"
            hint={`${trips.onTheRoad} yolda · toplam ${trips.upcomingScheduled} planlı sefer`}
            to="/seferler"
          />
        )}
        {!todayRow && summary.openTickets !== null && (
          <StatCard label="Bekleyen destek talebi" value={summary.openTickets} icon={LifeBuoy} tone="rose" to="/destek-talepleri" />
        )}
      </div>

      <div className="grid gap-6 xl:grid-cols-3">
        {days && (
          <div className="xl:col-span-2">
            <SectionCard
              title="Son 7 gün ciro"
              description={`Toplam ${formatMoney(weekRevenue)} · ${weekOrders} sipariş`}
              actions={
                <Link to="/raporlar" className="link inline-flex items-center gap-1 text-sm">
                  Rapora git <ArrowRight className="size-3.5" aria-hidden="true" />
                </Link>
              }
            >
              <BarChart
                label="Son yedi günün günlük cirosu"
                highlightLast
                format={formatWholeMoney}
                data={days.map((row) => ({
                  label: formatShortDay(row.date),
                  title: formatWeekdayDay(row.date),
                  value: row.revenue,
                  details: [`${row.orderCount} sipariş`, `${formatNumber(row.cargoKg)} kg · ${formatNumber(row.cargoDesi)} desi`],
                }))}
              />
            </SectionCard>
          </div>
        )}

        {shipments && (
          <div className={days ? '' : 'xl:col-span-3'}>
            <SectionCard title="Kargo akışı" description={`${pipelineTotal} aktif gönderi`}>
              <ul className="space-y-4">
                {pipeline.map((step) => {
                  const Icon = step.icon
                  const percent = pipelineTotal === 0 ? 0 : (step.count / pipelineTotal) * 100
                  return (
                    <li key={step.status}>
                      <Link to={`/kargolar?durum=${step.status}`} className="group block">
                        <div className="flex items-center justify-between gap-3 text-sm">
                          <span className="flex items-center gap-2 font-medium text-slate-700 group-hover:text-slate-900">
                            <Icon className="size-4 text-slate-400" aria-hidden="true" />
                            {step.label}
                          </span>
                          <span className="tabular font-semibold text-slate-900">{step.count}</span>
                        </div>
                        <div className="mt-2 h-1.5 overflow-hidden rounded-full bg-slate-100">
                          <div className={`h-full rounded-full ${step.color}`} style={{ width: `${percent}%` }} />
                        </div>
                      </Link>
                    </li>
                  )
                })}
              </ul>
              <div className="mt-5 flex items-center gap-2 rounded-xl bg-emerald-50 px-3 py-2.5 text-sm text-emerald-800 ring-1 ring-emerald-100">
                <CircleCheck className="size-4" aria-hidden="true" />
                <span>
                  Bugün <span className="tabular font-semibold">{shipments.deliveredToday}</span> kargo teslim edildi
                </span>
              </div>
            </SectionCard>
          </div>
        )}
      </div>

      {(summary.openTickets !== null && todayRow) || (days && todayRow) ? (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          {days && (
            <StatCard
              label="7 günlük ek ücret"
              value={formatMoney(days.reduce((sum, row) => sum + row.extraCharges, 0))}
              icon={Banknote}
              tone="emerald"
              hint="Gerçek ölçüm beyandan yüksek"
            />
          )}
          {days && (
            <StatCard
              label="7 günlük iade"
              value={formatMoney(days.reduce((sum, row) => sum + row.refunds, 0))}
              icon={Banknote}
              tone="slate"
              hint="Gerçek ölçüm beyandan düşük"
            />
          )}
          {days && (
            <StatCard
              label="7 günlük taşınan yük"
              value={`${formatNumber(days.reduce((sum, row) => sum + row.cargoKg, 0))} kg`}
              icon={PackageCheck}
              tone="sky"
              hint={`${formatNumber(days.reduce((sum, row) => sum + row.cargoDesi, 0))} desi`}
            />
          )}
          {summary.openTickets !== null && (
            <StatCard label="Bekleyen destek talebi" value={summary.openTickets} icon={LifeBuoy} tone="rose" to="/destek-talepleri" />
          )}
        </div>
      ) : null}
    </div>
  )
}
