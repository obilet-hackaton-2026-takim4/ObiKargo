import { orderStatusBadgeClass, orderStatusLabel } from '../lib/shipments'
import { Badge } from './Badge'

interface StatusBadgeProps {
  /** OrderStatus name, e.g. "InTransit". */
  status: string
  /** Turkish label from the API (`statusText`); falls back to the local map. */
  label?: string
}

export function StatusBadge({ status, label }: StatusBadgeProps) {
  return <Badge className={orderStatusBadgeClass(status)}>{label ?? orderStatusLabel(status)}</Badge>
}
