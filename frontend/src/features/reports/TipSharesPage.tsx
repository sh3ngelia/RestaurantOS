import { useId, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { ArrowLeft, CircleAlert, LoaderCircle, RefreshCw } from 'lucide-react'
import { toast } from 'sonner'

import { getErrorMessage } from '@/api/errors'
import { TIP_GROUPS, type TipGroup, type TipShares } from '@/api/reports'
import { EmptyState } from '@/components/EmptyState'
import { FormAlert, FormField } from '@/components/FormField'
import { PageHeader } from '@/components/PageHeader'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { useDocumentTitle } from '@/hooks/useDocumentTitle'
import { fieldDescribedBy } from '@/lib/forms'
import { cn } from '@/lib/utils'
import { useSaveTipShares, useTipShares } from './hooks'
import { TIP_GROUP_LABELS } from './tips'

const FIELD: Record<TipGroup, keyof TipShares> = {
  Service: 'servicePercent',
  Kitchen: 'kitchenPercent',
  Bar: 'barPercent',
}

/** Manager only: how the day's tips are shared between service, kitchen and bar. */
export function TipSharesPage() {
  useDocumentTitle('Tip shares')
  const query = useTipShares()

  return (
    <div className="max-w-xl space-y-4">
      <Button asChild variant="ghost" size="sm" className="-ml-3 text-muted-foreground">
        <Link to="/m/reports">
          <ArrowLeft aria-hidden="true" />
          Daily report
        </Link>
      </Button>
      <PageHeader
        title="Tip shares"
        description="Each day's tips are split between the groups by these shares, then equally between the people who worked."
      />
      {query.isPending ? (
        <Skeleton className="h-64 rounded-md" />
      ) : query.isError ? (
        <EmptyState
          icon={CircleAlert}
          title="Couldn’t load the tip shares"
          description={getErrorMessage(query.error)}
          action={
            <Button variant="outline" onClick={() => void query.refetch()}>
              <RefreshCw aria-hidden="true" />
              Try again
            </Button>
          }
        />
      ) : (
        <TipSharesForm shares={query.data} />
      )}
    </div>
  )
}

function TipSharesForm({ shares }: { shares: TipShares }) {
  const baseId = useId()
  const id = (group: TipGroup) => `${baseId}-${group}`
  const save = useSaveTipShares()
  const [values, setValues] = useState<Record<TipGroup, string>>(() => ({
    Service: String(shares.servicePercent),
    Kitchen: String(shares.kitchenPercent),
    Bar: String(shares.barPercent),
  }))
  const [submitted, setSubmitted] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)

  const parsed = Object.fromEntries(
    TIP_GROUPS.map((group) => {
      const text = values[group].trim()
      const value = /^\d+$/.test(text) ? Number(text) : null
      return [group, value !== null && value <= 100 ? value : null]
    }),
  ) as Record<TipGroup, number | null>
  const total = TIP_GROUPS.reduce((sum, group) => sum + (parsed[group] ?? 0), 0)
  const fieldError = (group: TipGroup) => (submitted && parsed[group] === null ? 'Use a whole number from 0 to 100.' : undefined)
  const allValid = TIP_GROUPS.every((group) => parsed[group] !== null)

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (save.isPending) return
    setSubmitted(true)
    setFormError(null)
    if (!allValid || total !== 100) return

    const input = Object.fromEntries(TIP_GROUPS.map((group) => [FIELD[group], parsed[group]])) as unknown as TipShares
    save.mutate(input, {
      onSuccess: () => toast.success('Tip shares saved'),
      onError: (error) => setFormError(getErrorMessage(error)),
    })
  }

  return (
    <form noValidate onSubmit={handleSubmit} className="space-y-5 rounded-md border border-border bg-card p-4" aria-busy={save.isPending}>
      <FormAlert message={formError} />

      <div className="grid gap-4 sm:grid-cols-3">
        {TIP_GROUPS.map((group) => (
          <FormField
            key={group}
            id={id(group)}
            label={TIP_GROUP_LABELS[group].title}
            hint={TIP_GROUP_LABELS[group].who}
            error={fieldError(group)}
          >
            <div className="relative">
              <Input
                id={id(group)}
                inputMode="numeric"
                autoComplete="off"
                value={values[group]}
                onChange={(e) => setValues((current) => ({ ...current, [group]: e.target.value }))}
                className="pr-8 tabular-nums"
                aria-invalid={!!fieldError(group)}
                aria-describedby={fieldDescribedBy(id(group), { error: fieldError(group), hint: true })}
              />
              <span className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-sm text-muted-foreground">
                %
              </span>
            </div>
          </FormField>
        ))}
      </div>

      <p
        aria-live="polite"
        className={cn('flex items-baseline justify-between border-t border-border pt-3 text-sm', total !== 100 && 'text-destructive')}
      >
        <span>{total === 100 ? 'Total' : 'The shares must add up to 100%.'}</span>
        <span className="font-semibold tabular-nums">{total}%</span>
      </p>
      <p className="text-xs text-muted-foreground">Managers and accountants are not part of the tip pool.</p>

      <div className="flex justify-end">
        <Button type="submit" disabled={save.isPending} aria-busy={save.isPending}>
          {save.isPending && <LoaderCircle className="animate-spin" aria-hidden="true" />}
          Save shares
        </Button>
      </div>
    </form>
  )
}
