import { useState, type FormEvent } from 'react'
import { LoaderCircle } from 'lucide-react'

import { FormField } from '@/components/FormField'
import {
  AlertDialog,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog'
import { Button } from '@/components/ui/button'
import { Textarea } from '@/components/ui/textarea'

const MAX_REASON = 500

interface VoidOrderDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  orderNumber: string
  /** Resolve to close; reject to keep the dialog open (the caller reports the error). */
  onConfirm: (reason: string) => Promise<unknown>
}

/**
 * Manager only. Voids an order whose items were already sent (e.g. the guests left): everything
 * not yet served is cancelled, and the reason is kept on the order.
 */
export function VoidOrderDialog({ open, onOpenChange, orderNumber, onConfirm }: VoidOrderDialogProps) {
  const [reason, setReason] = useState('')
  const [error, setError] = useState<string | undefined>()
  const [pending, setPending] = useState(false)

  function reset() {
    setReason('')
    setError(undefined)
  }

  function handleOpenChange(next: boolean) {
    if (pending) return
    if (!next) reset()
    onOpenChange(next)
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    const trimmed = reason.trim()
    if (!trimmed) {
      setError('A reason is required.')
      return
    }
    setPending(true)
    try {
      await onConfirm(trimmed)
      reset()
      onOpenChange(false)
    } catch {
      // The caller has already surfaced the error.
    } finally {
      setPending(false)
    }
  }

  return (
    <AlertDialog open={open} onOpenChange={handleOpenChange}>
      <AlertDialogContent>
        <form onSubmit={handleSubmit} className="space-y-4" noValidate>
          <AlertDialogHeader>
            <AlertDialogTitle>Void order #{orderNumber}?</AlertDialogTitle>
            <AlertDialogDescription>
              Everything that hasn&apos;t been served is cancelled, including items waiting at the pass. Served items stay on
              the record.
            </AlertDialogDescription>
          </AlertDialogHeader>
          <FormField id="void-reason" label="Reason" error={error}>
            <Textarea
              id="void-reason"
              value={reason}
              maxLength={MAX_REASON}
              rows={3}
              placeholder="e.g. Guests left before the mains"
              aria-invalid={!!error}
              aria-describedby={error ? 'void-reason-error' : undefined}
              onChange={(e) => {
                setReason(e.target.value)
                if (error) setError(undefined)
              }}
            />
          </FormField>
          <AlertDialogFooter>
            <AlertDialogCancel type="button" disabled={pending}>
              Keep order
            </AlertDialogCancel>
            <Button type="submit" variant="destructive" disabled={pending} aria-busy={pending}>
              {pending && <LoaderCircle className="animate-spin" aria-hidden="true" />}
              Void order
            </Button>
          </AlertDialogFooter>
        </form>
      </AlertDialogContent>
    </AlertDialog>
  )
}
