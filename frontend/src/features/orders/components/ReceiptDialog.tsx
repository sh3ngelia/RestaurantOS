import { CircleAlert, Printer, RefreshCw } from 'lucide-react'

import { getErrorMessage } from '@/api/errors'
import { EmptyState } from '@/components/EmptyState'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { useReceipt } from '../hooks'
import { ReceiptPrintCopy } from './ReceiptPrintCopy'
import { ReceiptView } from './ReceiptView'

interface ReceiptDialogProps {
  /** Kept while the dialog closes, so the receipt stays on screen during the fade. */
  orderId: string | null
  open: boolean
  onOpenChange: (open: boolean) => void
}

export function ReceiptDialog({ orderId, open, onOpenChange }: ReceiptDialogProps) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent closeLabel="Close receipt" className="max-w-md">
        {orderId && <ReceiptDialogBody orderId={orderId} />}
      </DialogContent>
    </Dialog>
  )
}

function ReceiptDialogBody({ orderId }: { orderId: string }) {
  const query = useReceipt(orderId)
  const receipt = query.data

  return (
    <>
      <DialogHeader>
        <DialogTitle>Receipt</DialogTitle>
        <DialogDescription>
          {receipt ? `Order #${receipt.orderNumber}${receipt.tableNumber !== null ? ` · Table ${receipt.tableNumber}` : ''}` : 'Loading the receipt'}
        </DialogDescription>
      </DialogHeader>

      {query.isPending ? (
        <Skeleton className="h-[28rem] w-full rounded-md" />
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
          <ReceiptPrintCopy receipt={receipt} />
        </>
      )}

      <DialogFooter>
        <Button onClick={() => window.print()} disabled={!receipt}>
          <Printer aria-hidden="true" />
          Print
        </Button>
      </DialogFooter>
    </>
  )
}
