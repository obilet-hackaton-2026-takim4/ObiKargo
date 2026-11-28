import Notice from './Notice'

/**
 * Business rule the customer must see before paying: declared kg/desi is re-measured
 * at drop-off and the price difference is charged or refunded.
 * Shown on the payment page and repeated on the order confirmation page.
 */
export default function MeasurementNotice() {
  return (
    <Notice tone="warning" title="Ölçüm ve fiyat farkı hakkında">
      <p>
        Beyan ettiğiniz ağırlık (kg) ve hacim (desi), kargonuzu teslim ettiğiniz noktada yeniden
        ölçülür. Ölçüm sonucu beyanınızdan farklı çıkarsa aradaki ücret farkı sizden tahsil
        edilebilir veya size iade edilebilir.
      </p>
    </Notice>
  )
}
