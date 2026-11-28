import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api, getErrorMessage } from '../api/client'
import type { ShipmentDetail, UpdateShipmentStatusRequest } from '../api/types'
import { SectionCard } from './SectionCard'

/** Manual status moves allowed by the contract. */
type StatusAction = 'Delivered' | 'Cancelled'

const primaryButtonClass =
  'rounded-md bg-indigo-600 px-3 py-2 text-sm font-semibold text-white hover:bg-indigo-700 disabled:opacity-60'

const dangerButtonClass =
  'rounded-md border border-red-300 bg-white px-3 py-2 text-sm font-semibold text-red-700 hover:bg-red-50 disabled:opacity-60'

const dangerSolidButtonClass =
  'rounded-md bg-red-600 px-3 py-2 text-sm font-semibold text-white hover:bg-red-700 disabled:opacity-60'

const secondaryButtonClass =
  'rounded-md border border-slate-300 bg-white px-3 py-2 text-sm font-medium text-slate-700 hover:bg-slate-100 disabled:opacity-60'

interface ShipmentStatusActionsProps {
  orderId: number
  /** OrderStatus name, e.g. "ReadyForPickup". */
  status: string
}

/**
 * Manual status moves: ReadyForPickup -> Delivered and Paid/Accepted -> Cancelled.
 * InTransit and ReadyForPickup come from the simulation, so they have no action here.
 */
export function ShipmentStatusActions({ orderId, status }: ShipmentStatusActionsProps) {
  const queryClient = useQueryClient()
  const [confirmingCancel, setConfirmingCancel] = useState(false)

  const statusMutation = useMutation({
    mutationFn: (nextStatus: StatusAction) => {
      const body: UpdateShipmentStatusRequest = { status: nextStatus }
      return api.post<ShipmentDetail>(`/api/admin/shipments/${orderId}/status`, body)
    },
    onSuccess: async () => {
      setConfirmingCancel(false)
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['admin', 'shipment', orderId] }),
        queryClient.invalidateQueries({ queryKey: ['admin', 'shipments'] }),
      ])
    },
  })

  const canDeliver = status === 'ReadyForPickup'
  const canCancel = status === 'Paid' || status === 'Accepted'

  if (!canDeliver && !canCancel) return null

  const isPending = statusMutation.isPending

  function submit(nextStatus: StatusAction) {
    statusMutation.reset()
    statusMutation.mutate(nextStatus)
  }

  return (
    <SectionCard title="Durum işlemleri" description="Bu kargo için izin verilen manuel durum değişiklikleri.">
      <div className="space-y-3">
        {canDeliver && (
          <div className="flex flex-wrap items-center gap-3">
            <button
              type="button"
              onClick={() => submit('Delivered')}
              disabled={isPending}
              className={primaryButtonClass}
            >
              {isPending ? 'Kaydediliyor…' : 'Teslim edildi'}
            </button>
            <p className="text-sm text-slate-600">Kargo alıcıya teslim edildiğinde işaretleyin.</p>
          </div>
        )}

        {canCancel && !confirmingCancel && (
          <div className="flex flex-wrap items-center gap-3">
            <button
              type="button"
              onClick={() => {
                statusMutation.reset()
                setConfirmingCancel(true)
              }}
              disabled={isPending}
              className={dangerButtonClass}
            >
              İptal et
            </button>
            <p className="text-sm text-slate-600">Kargo henüz teslim alınmadıysa gönderiyi iptal edebilirsiniz.</p>
          </div>
        )}

        {canCancel && confirmingCancel && (
          <div className="rounded-md border border-red-200 bg-red-50 p-4">
            <p className="text-sm font-semibold text-red-800">Gönderiyi iptal etmek istediğinize emin misiniz?</p>
            <p className="mt-1 text-sm text-red-700">Bu işlem geri alınamaz.</p>
            <div className="mt-3 flex flex-wrap gap-2">
              <button
                type="button"
                onClick={() => submit('Cancelled')}
                disabled={isPending}
                className={dangerSolidButtonClass}
              >
                {isPending ? 'Kaydediliyor…' : 'Evet, iptal et'}
              </button>
              <button
                type="button"
                onClick={() => {
                  setConfirmingCancel(false)
                  statusMutation.reset()
                }}
                disabled={isPending}
                className={secondaryButtonClass}
              >
                Vazgeç
              </button>
            </div>
          </div>
        )}

        {statusMutation.isSuccess && (
          <p role="status" className="rounded-md border border-emerald-200 bg-emerald-50 px-3 py-2 text-sm text-emerald-800">
            Durum güncellendi.
          </p>
        )}

        {statusMutation.isError && (
          <p role="alert" className="rounded-md border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700">
            {getErrorMessage(statusMutation.error)}
          </p>
        )}
      </div>
    </SectionCard>
  )
}
