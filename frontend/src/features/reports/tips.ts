import { TIP_GROUPS, type TipDistribution, type TipGroup, type TipPoolMember } from '@/api/reports'

export const TIP_GROUP_LABELS: Record<TipGroup, { title: string; who: string }> = {
  Service: { title: 'Service', who: 'Waiters and hosts' },
  Kitchen: { title: 'Kitchen', who: 'Kitchen staff' },
  Bar: { title: 'Bar', who: 'Bar staff' },
}

/**
 * The API reads a missing `worked` list as "the people who took payments", so an empty list
 * can't be sent. With nobody ticked nothing is shared out: the whole pool stays undistributed.
 */
export function withNobodyTicked(distribution: TipDistribution): TipDistribution {
  return {
    ...distribution,
    undistributed: distribution.total,
    groups: distribution.groups.map((g) => ({ ...g, amount: 0 })),
    staff: distribution.staff.map((s) => ({ ...s, worked: false, amount: 0 })),
  }
}

export function membersByGroup(staff: readonly TipPoolMember[]) {
  return TIP_GROUPS.map((group) => ({ group, members: staff.filter((s) => s.group === group) })).filter((g) => g.members.length > 0)
}
