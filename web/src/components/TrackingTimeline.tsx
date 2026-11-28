import type { TrackingEvent } from '../api/types'
import { formatDateTime } from '../lib/format'

function eventLocation(event: TrackingEvent): string {
  return [event.stationName, event.districtName, event.cityName].filter(Boolean).join(', ')
}

/** Shipment history, newest first (the API returns oldest first). The latest event is highlighted. */
export default function TrackingTimeline({ events }: { events: TrackingEvent[] }) {
  if (events.length === 0) {
    return <p className="text-sm text-slate-500">Henüz bir gönderi hareketi yok.</p>
  }

  const newestFirst = [...events].reverse()

  return (
    <ol className="relative ml-1.5 border-l-2 border-slate-200">
      {newestFirst.map((event, index) => {
        const location = eventLocation(event)
        const isLatest = index === 0
        return (
          <li key={`${event.occurredAt}-${event.type}-${index}`} className="relative pb-6 pl-6 last:pb-0">
            <span
              aria-hidden="true"
              className={`absolute top-1 -left-[9px] size-4 rounded-full ring-4 ring-white ${
                isLatest ? 'bg-accent-600 shadow-[0_0_0_6px_rgb(242_106_20/0.18)]' : 'bg-brand-200'
              }`}
            />
            <p className={`font-bold ${isLatest ? 'text-slate-900' : 'text-slate-700'}`}>
              {event.title}
              {isLatest ? <span className="sr-only"> (son hareket)</span> : null}
            </p>
            {event.description ? <p className="mt-0.5 text-sm text-slate-600">{event.description}</p> : null}
            <p className="mt-1 text-xs text-slate-500">
              <time dateTime={event.occurredAt} className="font-semibold text-slate-600">
                {formatDateTime(event.occurredAt)}
              </time>
              {location ? ` · ${location}` : ''}
            </p>
          </li>
        )
      })}
    </ol>
  )
}
