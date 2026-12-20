import { createPortal } from 'react-dom'

import type { Receipt } from '@/api/orders'
import { ReceiptView } from './ReceiptView'

/** The copy that goes on paper. Everything else on the page is hidden when printing (see index.css). */
export function ReceiptPrintCopy({ receipt }: { receipt: Receipt }) {
  return createPortal(
    <div data-print className="hidden print:block">
      <ReceiptView receipt={receipt} className="max-w-[80mm] rounded-none border-0 bg-transparent p-0" />
    </div>,
    document.body,
  )
}
