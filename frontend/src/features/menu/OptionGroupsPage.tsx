import { useState } from 'react'
import { AnimatePresence, motion } from 'motion/react'
import { CircleAlert, ListChecks, Pencil, Plus, RefreshCw, Trash2 } from 'lucide-react'
import { toast } from 'sonner'

import { ApiError, getErrorMessage } from '@/api/errors'
import type { OptionGroup } from '@/api/menu'
import { ConfirmDialog } from '@/components/ConfirmDialog'
import { EmptyState } from '@/components/EmptyState'
import { PageHeader } from '@/components/PageHeader'
import { StatusChip } from '@/components/StatusChip'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { useDocumentTitle } from '@/hooks/useDocumentTitle'
import { formatPrice } from '@/lib/format'
import { listItemMotion } from '@/lib/motion'
import { MenuSectionNav } from './components/MenuSectionNav'
import { OptionGroupFormSheet } from './components/OptionGroupFormSheet'
import { notifyMenuError, useDeleteOptionGroup, useOptionGroups } from './hooks'
import { choiceRule } from './options'

type DialogState = { open: boolean; group: OptionGroup | null }
const CLOSED: DialogState = { open: false, group: null }

/** Option groups for the Manager: what the waiter asks with a dish, such as doneness, sauces and sides. */
export function OptionGroupsPage() {
  useDocumentTitle('Options')
  const query = useOptionGroups()
  const deleteGroup = useDeleteOptionGroup()
  // Dialog state keeps its subject while closing so exit animations don't flash empty content.
  const [form, setForm] = useState<DialogState>(CLOSED)
  const [deleting, setDeleting] = useState<DialogState>(CLOSED)

  const groups = query.data ?? []
  const nextDisplayOrder = groups.reduce((max, g) => Math.max(max, g.displayOrder + 1), 1)
  const usedBy = deleting.group?.usedBy ?? []

  async function runDelete() {
    const group = deleting.group
    if (!group) return
    try {
      await deleteGroup.mutateAsync(group)
      toast.success(`${group.name} deleted`)
    } catch (error) {
      notifyMenuError(error, `Couldn't delete ${group.name}`)
      // Already deleted elsewhere: nothing left to confirm, so let the dialog close.
      if (!(error instanceof ApiError && error.status === 404)) throw error
    }
  }

  const newGroup = (
    <Button onClick={() => setForm({ open: true, group: null })}>
      <Plus aria-hidden="true" />
      New group
    </Button>
  )

  return (
    <div className="space-y-5">
      <MenuSectionNav />

      <PageHeader
        title="Options"
        description="What the waiter asks with a dish. A group can be used on several dishes."
        actions={query.isSuccess && newGroup}
      />

      {query.isPending ? (
        <div role="status" aria-label="Loading options" className="divide-y divide-border rounded-md border border-border bg-card">
          {Array.from({ length: 3 }, (_, i) => (
            <div key={i} className="space-y-2 px-3 py-3">
              <Skeleton className="h-4 w-40" />
              <Skeleton className="h-4 w-64" />
            </div>
          ))}
        </div>
      ) : query.isError ? (
        <EmptyState
          icon={CircleAlert}
          title="Couldn’t load options"
          description={getErrorMessage(query.error)}
          action={
            <Button variant="outline" onClick={() => void query.refetch()}>
              <RefreshCw aria-hidden="true" />
              Try again
            </Button>
          }
        />
      ) : groups.length === 0 ? (
        <EmptyState
          icon={ListChecks}
          title="No options"
          description="Add a group, such as Doneness or Side, then choose it on the dishes that need it."
          action={newGroup}
        />
      ) : (
        <ul aria-label="Option groups" className="divide-y divide-border overflow-hidden rounded-md border border-border bg-card">
          <AnimatePresence initial={false} mode="popLayout">
            {groups.map((group) => (
              <motion.li key={group.id} {...listItemMotion}>
                <GroupRow
                  group={group}
                  onEdit={() => setForm({ open: true, group })}
                  onDelete={() => setDeleting({ open: true, group })}
                />
              </motion.li>
            ))}
          </AnimatePresence>
        </ul>
      )}

      <OptionGroupFormSheet
        open={form.open}
        onOpenChange={(open) => setForm((s) => ({ ...s, open }))}
        group={form.group}
        nextDisplayOrder={nextDisplayOrder}
      />
      {deleting.group && (
        <ConfirmDialog
          open={deleting.open}
          onOpenChange={(open) => setDeleting((s) => ({ ...s, open }))}
          title={`Delete ${deleting.group.name}?`}
          description={
            usedBy.length > 0
              ? `${usedBy.join(', ')} ${usedBy.length === 1 ? 'uses' : 'use'} it. Take it off ${usedBy.length === 1 ? 'that dish' : 'those dishes'} first.`
              : "Orders keep the options they were taken with. This can't be undone."
          }
          confirmLabel="Delete group"
          confirmDisabled={usedBy.length > 0}
          onConfirm={runDelete}
        />
      )}
    </div>
  )
}

function GroupRow({ group, onEdit, onDelete }: { group: OptionGroup; onEdit: () => void; onDelete: () => void }) {
  const nameId = `option-group-${group.id}`
  return (
    <article aria-labelledby={nameId} className="flex items-start gap-3 px-3 py-3">
      <div className="min-w-0 flex-1 space-y-1.5">
        <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
          <h3 id={nameId} className="text-sm font-medium break-words">
            {group.name}
          </h3>
          <StatusChip tone={group.minChoices > 0 ? 'neutral' : 'muted'}>{choiceRule(group)}</StatusChip>
        </div>
        <ul className="flex flex-wrap gap-x-3 gap-y-0.5 text-[13px]">
          {group.options.map((option) => (
            <li key={option.id}>
              {option.name}
              {option.side && <span className="text-muted-foreground"> ({option.side.stationName})</span>}
              {option.surcharge > 0 && <span className="text-muted-foreground tabular-nums"> +{formatPrice(option.surcharge)}</span>}
              {!option.isAvailable && <span className="text-muted-foreground"> 86’d</span>}
            </li>
          ))}
        </ul>
        <p className="text-xs text-muted-foreground">{group.usedBy.length > 0 ? `On ${group.usedBy.join(', ')}` : 'Not on any dish yet'}</p>
      </div>
      <div className="flex shrink-0 items-center gap-0.5">
        <Button variant="ghost" size="icon-sm" className="text-muted-foreground" onClick={onEdit} aria-label={`Edit ${group.name}`} title="Edit">
          <Pencil aria-hidden="true" />
        </Button>
        <Button
          variant="ghost"
          size="icon-sm"
          className="text-muted-foreground hover:bg-destructive/10 hover:text-destructive"
          onClick={onDelete}
          aria-label={`Delete ${group.name}`}
          title="Delete"
        >
          <Trash2 aria-hidden="true" />
        </Button>
      </div>
    </article>
  )
}
