import { createPortal } from 'react-dom'
import { Link, useParams } from 'react-router'
import { ArrowLeft, CircleAlert, Printer, RefreshCw } from 'lucide-react'

import { getErrorMessage } from '@/api/errors'
import { EmptyState } from '@/components/EmptyState'
import { PageHeader } from '@/components/PageHeader'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { useDocumentTitle } from '@/hooks/useDocumentTitle'
import { ReceiptView } from './components/ReceiptView'
import { useReceipt } from './hooks'

export function ReceiptPage() {
  const { orderId } = useParams()
  const query = useReceipt(orderId)
  const receipt = query.data
  useDocumentTitle(receipt ? `Receipt #${receipt.orderNumber}` : 'Receipt')

  return (
    <div className="space-y-4">
      <Button asChild variant="ghost" size="sm" className="-ml-3 text-muted-foreground">
        <Link to={`/m/orders/${orderId}`}>
          <ArrowLeft aria-hidden="true" />
          Back to the order
        </Link>
      </Button>

      <PageHeader
        title="Receipt"
        description={receipt && `Order #${receipt.orderNumber}${receipt.tableNumber !== null ? ` · Table ${receipt.tableNumber}` : ''}`}
        actions={
          <Button onClick={() => window.print()} disabled={!receipt}>
            <Printer aria-hidden="true" />
            Print
          </Button>
        }
      />

      {query.isPending ? (
        <Skeleton className="mx-auto h-[28rem] w-full max-w-sm rounded-md" />
      ) : query.isError || !receipt ? (
        <EmptyState
          icon={CircleAlert}
          title="Couldn’t load the receipt"
          description={getErrorMessage(query.error)}
          action={
            <Button variant="outline" onClick={() => void query.refetch()}>
              <RefreshCw aria-hidden="true" />
              Try again
            </Button>
          }
        />
      ) : (
        <>
          <ReceiptView receipt={receipt} />
          {/* The app is hidden when printing (see index.css); only this copy goes on paper. */}
          {createPortal(
            <div data-print className="hidden print:block">
              <ReceiptView receipt={receipt} className="max-w-[80mm] rounded-none border-0 bg-transparent p-0" />
            </div>,
            document.body,
          )}
        </>
      )}
    </div>
  )
}
