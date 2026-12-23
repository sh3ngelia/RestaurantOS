import { useState } from 'react'
import { LockOpen } from 'lucide-react'
import { toast } from 'sonner'

import { getErrorMessage } from '@/api/errors'
import type { TipDistribution, TipGroup, TipPoolMember } from '@/api/reports'
import { StatusChip } from '@/components/StatusChip'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { useSession } from '@/features/auth/useAuth'
import { formatShortDay } from '@/lib/dates'
import { formatPrice, priceInputValue } from '@/lib/format'
import { STATUS_TONE_CLASSES } from '@/lib/status-tones'
import { cn } from '@/lib/utils'
import { useReopenTips, useSaveTips } from '../hooks'
import { TIP_GROUP_LABELS, membersByGroup, parseCents, toCents } from '../tips'
import { Section } from './Section'

interface TipDistributionSectionProps {
  day: string
  distribution: TipDistribution
  /** Null while the server's default ticks apply. */
  worked: string[] | null
  /** True while the amounts on screen still belong to the previous ticks. */
  refreshing: boolean
  onWorkedChange: (worked: string[] | null) => void
}

export function TipDistributionSection({ day, distribution, worked, refreshing, onWorkedChange }: TipDistributionSectionProps) {
  const isManager = useSession().role === 'Manager'
  // Typed amounts by person. Everyone else gets the calculated amount.
  const [edits, setEdits] = useState<Record<string, string>>({})
  const save = useSaveTips(day)
  const reopen = useReopenTips(day)

  if (distribution.saved) {
    return (
      <SavedTips
        distribution={distribution}
        saved={distribution.saved}
        isManager={isManager}
        reopening={reopen.isPending || refreshing}
        onReopen={() =>
          reopen.mutate(undefined, {
            onSuccess: () => {
              // Start from what was saved, so only the correction has to be typed.
              onWorkedChange(distribution.staff.map((s) => s.userId))
              setEdits(Object.fromEntries(distribution.staff.filter((s) => s.editedByHand).map((s) => [s.userId, priceInputValue(s.amount)])))
            },
            onError: (error) => toast.error('Couldn’t reopen the day', { description: getErrorMessage(error) }),
          })
        }
      />
    )
  }

  const { staff } = distribution
  const ticked = new Set(worked ?? staff.filter((s) => s.worked).map((s) => s.userId))
  const centsOf = (member: TipPoolMember) => {
    if (!ticked.has(member.userId)) return 0
    const edit = edits[member.userId]
    return edit === undefined ? toCents(member.amount) : parseCents(edit)
  }
  const sumCents = (members: readonly TipPoolMember[]) => members.reduce((sum, member) => sum + (centsOf(member) ?? 0), 0)
  const difference = toCents(distribution.total) - sumCents(staff)
  const invalid = staff.some((member) => centsOf(member) === null)
  const canSave = !invalid && difference === 0 && ticked.size > 0 && !refreshing && !save.isPending

  function changeTicks(next: Set<string>) {
    setEdits((current) => Object.fromEntries(Object.entries(current).filter(([userId]) => next.has(userId))))
    onWorkedChange([...next])
  }

  function setTicked(members: readonly TipPoolMember[], on: boolean) {
    const next = new Set(ticked)
    for (const { userId } of members) {
      if (on) next.add(userId)
      else next.delete(userId)
    }
    changeTicks(next)
  }

  function submit() {
    const amounts = staff
      .filter((member) => ticked.has(member.userId))
      .map((member) => ({ userId: member.userId, amount: (centsOf(member) ?? 0) / 100 }))
    save.mutate(amounts, {
      onSuccess: () => {
        setEdits({})
        toast.success('Tip distribution saved')
      },
      onError: (error) => toast.error('Couldn’t save the tips', { description: getErrorMessage(error) }),
    })
  }

  return (
    <Section
      title="Tip distribution"
      description="Tick who worked. The tips are split by group share, then equally inside each group."
      actions={
        <div className="flex flex-wrap justify-end gap-1">
          {worked !== null && (
            <Button variant="ghost" size="sm" onClick={() => onWorkedChange(null)}>
              Tick who took payments
            </Button>
          )}
          <Button variant="outline" size="sm" disabled={ticked.size === staff.length} onClick={() => setTicked(staff, true)}>
            Select all
          </Button>
          <Button variant="outline" size="sm" disabled={ticked.size === 0} onClick={() => setTicked(staff, false)}>
            Clear
          </Button>
        </div>
      }
    >
      <div aria-busy={refreshing} className={cn('space-y-4 transition-opacity duration-150', refreshing && 'opacity-60')}>
        <GroupTotals
          groups={distribution.groups.map(({ group, sharePercent }) => ({
            group,
            sharePercent,
            amount: sumCents(staff.filter((s) => s.group === group)) / 100,
          }))}
        />

        <div className="grid gap-4 md:grid-cols-3">
          {membersByGroup(staff).map(({ group, members }) => (
            <fieldset key={group}>
              <legend className="sr-only">{TIP_GROUP_LABELS[group].who}</legend>
              <GroupToggle
                label={TIP_GROUP_LABELS[group].who}
                ticked={members.filter((m) => ticked.has(m.userId)).length}
                total={members.length}
                onChange={(on) => setTicked(members, on)}
              />
              <ul className="divide-y divide-border">
                {members.map((member) => {
                  const cents = centsOf(member)
                  const isTicked = ticked.has(member.userId)
                  return (
                    <li key={member.userId} className="flex min-h-11 items-center gap-3">
                      <label className="touch-target flex min-w-0 flex-1 cursor-pointer items-center gap-3 py-2 text-sm">
                        <input
                          type="checkbox"
                          className="size-4 shrink-0 accent-foreground"
                          checked={isTicked}
                          onChange={(e) => setTicked([member], e.target.checked)}
                        />
                        <span className="min-w-0 flex-1 truncate">{member.fullName}</span>
                      </label>
                      {isManager && isTicked ? (
                        <Input
                          type="text"
                          inputMode="decimal"
                          autoComplete="off"
                          aria-label={`Tip for ${member.fullName}`}
                          aria-invalid={cents === null || undefined}
                          value={edits[member.userId] ?? priceInputValue(member.amount)}
                          onChange={(e) => setEdits((current) => ({ ...current, [member.userId]: e.target.value }))}
                          className={cn(
                            'h-8 w-24 text-right tabular-nums',
                            cents !== null && cents !== toCents(member.amount) && 'border-status-attention/60',
                          )}
                        />
                      ) : (
                        <span className={cn('text-sm tabular-nums', !cents && 'text-muted-foreground')}>{formatPrice((cents ?? 0) / 100)}</span>
                      )}
                    </li>
                  )
                })}
              </ul>
            </fieldset>
          ))}
        </div>

        {distribution.total === 0 ? (
          <p className="text-sm text-muted-foreground">No tips on this day, so there is nothing to save.</p>
        ) : (
          <div className="flex flex-wrap items-center gap-2 border-t border-border pt-3">
            {refreshing ? (
              <p className="text-sm text-muted-foreground">Calculating…</p>
            ) : (
              <Difference cents={difference} invalid={invalid} nobodyTicked={ticked.size === 0} />
            )}
            <div className="ml-auto flex gap-2">
              {Object.keys(edits).length > 0 && (
                <Button variant="ghost" onClick={() => setEdits({})}>
                  Reset amounts
                </Button>
              )}
              <Button disabled={!canSave} onClick={submit}>
                {save.isPending ? 'Saving…' : 'Save distribution'}
              </Button>
            </div>
          </div>
        )}
      </div>
    </Section>
  )
}

function SavedTips({
  distribution,
  saved,
  isManager,
  reopening,
  onReopen,
}: {
  distribution: TipDistribution
  saved: NonNullable<TipDistribution['saved']>
  isManager: boolean
  reopening: boolean
  onReopen: () => void
}) {
  return (
    <Section
      title="Tip distribution"
      description={`Saved by ${saved.savedBy} on ${formatShortDay(saved.savedAt.slice(0, 10))} at ${saved.savedAt.slice(11, 16)}.`}
      actions={
        isManager && (
          <Button variant="outline" size="sm" disabled={reopening} onClick={onReopen}>
            <LockOpen aria-hidden="true" />
            Reopen
          </Button>
        )
      }
    >
      <div className="space-y-4">
        <GroupTotals groups={distribution.groups} />

        {distribution.undistributed !== 0 && (
          <p className={cn('rounded-md border px-3 py-2 text-sm', STATUS_TONE_CLASSES.warning.surface)}>
            The tips of this day are now {formatPrice(distribution.total)}, {formatPrice(Math.abs(distribution.undistributed))}{' '}
            {distribution.undistributed > 0 ? 'more' : 'less'} than when it was saved.{' '}
            {isManager ? 'Reopen the day to share them out again.' : 'A manager can reopen the day.'}
          </p>
        )}

        <div className="grid gap-4 md:grid-cols-3">
          {membersByGroup(distribution.staff).map(({ group, members }) => (
            <div key={group}>
              <h3 className="mb-1 text-xs font-medium text-muted-foreground">{TIP_GROUP_LABELS[group].who}</h3>
              <ul className="divide-y divide-border">
                {members.map((member) => (
                  <li key={member.userId} className="flex items-center gap-3 py-2 text-sm">
                    <span className="min-w-0 flex-1 truncate">{member.fullName}</span>
                    {member.editedByHand && <StatusChip tone="warning">Edited</StatusChip>}
                    <span className="tabular-nums">{formatPrice(member.amount)}</span>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </div>
      </div>
    </Section>
  )
}

function GroupTotals({ groups }: { groups: TipDistribution['groups'] }) {
  return (
    <ul className="grid gap-2 sm:grid-cols-3">
      {groups.map(({ group, sharePercent, amount }: { group: TipGroup; sharePercent: number | null; amount: number }) => (
        <li key={group} className="rounded-md border border-border p-3">
          <p className="text-[13px] text-muted-foreground">
            {TIP_GROUP_LABELS[group].title}
            {sharePercent !== null && ` · ${sharePercent}%`}
          </p>
          <p className="mt-1 text-lg leading-none font-semibold tabular-nums">{formatPrice(amount)}</p>
        </li>
      ))}
    </ul>
  )
}

function GroupToggle({
  label,
  ticked,
  total,
  onChange,
}: {
  label: string
  ticked: number
  total: number
  onChange: (on: boolean) => void
}) {
  const all = ticked === total
  return (
    <label className="touch-target flex cursor-pointer items-center gap-3 border-b border-border py-2 text-xs font-medium text-muted-foreground">
      <input
        type="checkbox"
        aria-label={`All ${label.toLowerCase()}`}
        className="size-4 shrink-0 accent-foreground"
        checked={all}
        ref={(input) => {
          if (input) input.indeterminate = ticked > 0 && !all
        }}
        onChange={() => onChange(!all)}
      />
      {label}
    </label>
  )
}

function Difference({ cents, invalid, nobodyTicked }: { cents: number; invalid: boolean; nobodyTicked: boolean }) {
  let text = 'Everything is shared out.'
  let tone: keyof typeof STATUS_TONE_CLASSES = 'active'
  if (invalid) {
    text = 'Enter amounts like 12.50.'
    tone = 'danger'
  } else if (cents > 0) {
    text = `${formatPrice(cents / 100)} still unassigned.${nobodyTicked ? ' Tick who worked.' : ''}`
    tone = 'warning'
  } else if (cents < 0) {
    text = `${formatPrice(-cents / 100)} over.`
    tone = 'danger'
  }
  return (
    <p role="status" className={cn('text-sm font-medium', STATUS_TONE_CLASSES[tone].text)}>
      {text}
    </p>
  )
}
