import type { TrackingEvent } from '../api/types'
import { formatDateTime } from '../lib/format'

function eventLocation(event: TrackingEvent): string {
  return [event.stationName, event.districtName, event.cityName].filter(Boolean).join(', ')
}

/** Shipment history. Placeholder design: events are rendered in the order the API returns them. */
export default function TrackingTimeline({ events }: { events: TrackingEvent[] }) {
  if (events.length === 0) {
    return <p className="text-sm text-slate-500">Henüz bir gönderi hareketi yok.</p>
  }

  return (
    <ol className="space-y-5 border-l-2 border-brand-200 pl-5">
      {events.map((event, index) => {
        const location = eventLocation(event)
        return (
          <li key={`${event.occurredAt}-${event.type}-${index}`} className="relative">
            <span
              aria-hidden="true"
              className="absolute top-1.5 -left-[27px] size-3 rounded-full bg-brand-600 ring-4 ring-white"
            />
            <p className="font-semibold text-slate-900">{event.title}</p>
            <p className="text-sm text-slate-600">{event.description}</p>
            <p className="mt-1 text-xs text-slate-500">
              <time dateTime={event.occurredAt}>{formatDateTime(event.occurredAt)}</time>
              {location ? ` · ${location}` : ''}
            </p>
          </li>
        )
      })}
    </ol>
  )
}
