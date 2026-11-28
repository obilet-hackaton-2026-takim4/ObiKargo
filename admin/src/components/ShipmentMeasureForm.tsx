import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { ApiError, api, getErrorMessage } from '../api/client'
import type { MeasureRequest, MeasureResponse } from '../api/types'
import { formatMoney, formatSignedMoney } from '../lib/format'
import { formatMeasurement, priceDifferenceClass, priceDifferenceLabel } from '../lib/shipments'
import { useDebouncedValue } from '../lib/useDebouncedValue'
import { SectionCard } from './SectionCard'

const inputClass = 'field-input'

const labelClass = 'field-label'

const SETTLEMENT_LABELS: Record<string, string> = {
  None: 'Fark yok',
  ExtraCharge: 'Ek ücret',
  Refund: 'İade',
}

const MAX_VALUE = 1000

interface ShipmentMeasureFormProps {
  orderId: number
  declaredKg: number
  declaredDesi: number
  /** OrderStatus name; the endpoint accepts only "Paid" orders. */
  status: string
}

/** First message of the `errors` object when the API rejected the body, else the generic message. */
function mutationErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    const fieldMessages = Object.values(error.problem?.errors ?? {}).flat()
    if (fieldMessages.length > 0) return fieldMessages.join(' ')
  }
  return getErrorMessage(error)
}
/** The values the endpoints accept, or null while the inputs are empty or out of range. */
function parseMeasurement(kgText: string, desiText: string): MeasureRequest | null {
  if (kgText === '' || desiText === '') return null
  const actualKg = Number(kgText)
  const actualDesi = Number(desiText)
  if (!Number.isFinite(actualKg) || !Number.isFinite(actualDesi)) return null
  if (actualKg < 0 || actualDesi < 0 || actualKg > MAX_VALUE || actualDesi > MAX_VALUE) return null
  if (actualKg <= 0 && actualDesi <= 0) return null
  return { actualKg, actualDesi }
}

/**
 * The drop-off measurement (C3). Only a "Teslim bekleniyor" (Paid) order can be measured. While the clerk types,
 * the server previews the settlement (POST /measure/preview) with the order's own tariff copy, so the difference is
 * visible before anything is saved; the save then records exactly those numbers.
 */
export function ShipmentMeasureForm({ orderId, declaredKg, declaredDesi, status }: ShipmentMeasureFormProps) {
  const queryClient = useQueryClient()
  const [kg, setKg] = useState('')
  const [desi, setDesi] = useState('')
  const [inputError, setInputError] = useState<string | null>(null)

  const measureMutation = useMutation({
    mutationFn: (body: MeasureRequest) => api.post<MeasureResponse>(`/api/admin/shipments/${orderId}/measure`, body),
    onSuccess: async () => {
      setInputError(null)
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['admin', 'shipment', orderId] }),
        queryClient.invalidateQueries({ queryKey: ['admin', 'shipments'] }),
      ])
    },
  })

  const canMeasure = status === 'Paid'
  const debouncedKg = useDebouncedValue(kg)
  const debouncedDesi = useDebouncedValue(desi)
  const previewBody = parseMeasurement(debouncedKg, debouncedDesi)

  // Pre-save preview: the server computes the settlement with the order's own tariff copy, exactly as the save will.
  const previewQuery = useQuery({
    // Not under ['admin', 'shipment', orderId]: saving invalidates that key, and a preview refetched for an order that
    // is no longer "Paid" only earns a 409.
    queryKey: ['admin', 'measure-preview', orderId, debouncedKg, debouncedDesi],
    queryFn: ({ signal }) =>
      api.post<MeasureResponse>(`/api/admin/shipments/${orderId}/measure/preview`, previewBody, { signal }),
    enabled: canMeasure && previewBody !== null,
    // Typing fires a request per debounced change; a failed preview is not worth retrying.
    retry: false,
  })
  if (!canMeasure && !measureMutation.isSuccess) return null

  function submit() {
    const actualKg = Number(kg)
    const actualDesi = Number(desi)
    if (!Number.isFinite(actualKg) || !Number.isFinite(actualDesi) || actualKg < 0 || actualDesi < 0) {
      setInputError('Kg ve desi sıfırdan küçük olamaz.')
      return
    }
    if (actualKg > MAX_VALUE || actualDesi > MAX_VALUE) {
      setInputError('Kg ve desi en fazla 1000 olabilir.')
      return
    }
    if (actualKg <= 0 && actualDesi <= 0) {
      setInputError('Kg veya desi değerlerinden en az biri sıfırdan büyük olmalıdır.')
      return
    }

    setInputError(null)
    measureMutation.mutate({ actualKg, actualDesi })
  }

  const result = measureMutation.data
  const isPending = measureMutation.isPending

  return (
    <SectionCard
      title="Ölçüm gir"
      description={canMeasure ? undefined : 'Bu gönderinin ölçümü kaydedildi.'}
    >
      <div className="space-y-4">
        {canMeasure && (
          <>
            <p className="text-sm text-slate-600">
              Beyan edilen: <span className="font-medium text-slate-900">{formatMeasurement(declaredKg, declaredDesi)}</span>.
              Gerçek değerleri girin; kaydetmeden önce fark aşağıda hesaplanır.
            </p>

            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label htmlFor="actualKg" className={labelClass}>
                  Gerçek ağırlık (kg)
                </label>
                <input
                  id="actualKg"
                  type="number"
                  min={0}
                  max={MAX_VALUE}
                  step="0.5"
                  inputMode="decimal"
                  value={kg}
                  onChange={(event) => setKg(event.target.value)}
                  className={inputClass}
                />
              </div>
              <div>
                <label htmlFor="actualDesi" className={labelClass}>
                  Gerçek desi
                </label>
                <input
                  id="actualDesi"
                  type="number"
                  min={0}
                  max={MAX_VALUE}
                  step="0.5"
                  inputMode="decimal"
                  value={desi}
                  onChange={(event) => setDesi(event.target.value)}
                  className={inputClass}
                />
              </div>
            </div>

            {previewQuery.data && (
              <div className="rounded-md border border-slate-200 bg-slate-50 px-4 py-3" aria-live="polite">
                <p className="text-sm font-semibold text-slate-900">Kaydedilirse</p>
                <dl className="mt-2 space-y-1 text-sm">
                  <div className="flex items-baseline justify-between gap-4">
                    <dt className="text-slate-600">Yeni tutar</dt>
                    <dd className="font-medium text-slate-900">{formatMoney(previewQuery.data.actualPrice)}</dd>
                  </div>
                  <div className="flex items-baseline justify-between gap-4">
                    <dt className="text-slate-600">Fark</dt>
                    <dd className={`font-medium ${priceDifferenceClass(previewQuery.data.priceDifference)}`}>
                      {formatSignedMoney(previewQuery.data.priceDifference)}
                      <span className="ml-2 text-xs font-normal text-slate-500">
                        {SETTLEMENT_LABELS[previewQuery.data.settlement] ??
                          priceDifferenceLabel(previewQuery.data.priceDifference)}
                      </span>
                    </dd>
                  </div>
                </dl>
              </div>
            )}

            <div className="flex flex-wrap items-center gap-3">
              <button
                type="button"
                onClick={submit}
                disabled={isPending}
                className="rounded-md bg-brand-700 px-3 py-2 text-sm font-semibold text-white hover:bg-brand-800 disabled:opacity-60"
              >
                {isPending ? 'Kaydediliyor…' : 'Ölçümü kaydet'}
              </button>
              {inputError && (
                <p role="alert" className="text-sm text-red-700">
                  {inputError}
                </p>
              )}
            </div>
          </>
        )}

        {result && (
          <div className="rounded-md border border-slate-200 bg-slate-50 px-4 py-3">
            <p className="text-sm font-semibold text-slate-900">Ölçüm kaydedildi</p>
            <dl className="mt-2 space-y-1 text-sm">
              <div className="flex items-baseline justify-between gap-4">
                <dt className="text-slate-600">Yeni tutar</dt>
                <dd className="font-medium text-slate-900">{formatMoney(result.actualPrice)}</dd>
              </div>
              <div className="flex items-baseline justify-between gap-4">
                <dt className="text-slate-600">Fark</dt>
                <dd className={`font-medium ${priceDifferenceClass(result.priceDifference)}`}>
                  {formatSignedMoney(result.priceDifference)}
                  <span className="ml-2 text-xs font-normal text-slate-500">
                    {SETTLEMENT_LABELS[result.settlement] ?? priceDifferenceLabel(result.priceDifference)}
                  </span>
                </dd>
              </div>
            </dl>
          </div>
        )}

        {measureMutation.isError && (
          <p role="alert" className="rounded-md border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700">
            {mutationErrorMessage(measureMutation.error)}
          </p>
        )}
      </div>
    </SectionCard>
  )
}
