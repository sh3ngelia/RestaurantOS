import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { reportKeys, reportsApi, type TipAmount, type TipShares } from '@/api/reports'

/** Payments refresh reports through OrderChanged; Accountants are not on the floor group, so this polls too. */
const FALLBACK_REFETCH_MS = 60_000

export function useDailyReport(date: string, worked: readonly string[] | null) {
  return useQuery({
    queryKey: reportKeys.daily(date, worked),
    queryFn: ({ signal }) => reportsApi.daily(date, worked, signal),
    // Ticking someone refetches; keep that day's figures on screen meanwhile, but never another day's.
    placeholderData: (previous, previousQuery) => (previousQuery?.queryKey[2] === date ? previous : undefined),
    refetchInterval: FALLBACK_REFETCH_MS,
    refetchOnWindowFocus: true,
  })
}

export function useSaveTips(date: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (staff: readonly TipAmount[]) => reportsApi.saveTips(date, staff),
    onSettled: () => queryClient.invalidateQueries({ queryKey: reportKeys.all }),
  })
}

export function useReopenTips(date: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => reportsApi.reopenTips(date),
    // Not waited for: the page sets its ticks first, so the report loads with them and not with the defaults.
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: reportKeys.all })
    },
  })
}

export function useDaySummary({ enabled = true }: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: reportKeys.today(),
    queryFn: ({ signal }) => reportsApi.today(signal),
    enabled,
    refetchInterval: FALLBACK_REFETCH_MS,
    refetchOnWindowFocus: true,
  })
}

export function useTipShares() {
  return useQuery({
    queryKey: reportKeys.tipShares(),
    queryFn: ({ signal }) => reportsApi.tipShares(signal),
  })
}

export function useSaveTipShares() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: TipShares) => reportsApi.updateTipShares(input),
    onSuccess: (saved) => {
      queryClient.setQueryData(reportKeys.tipShares(), saved)
      void queryClient.invalidateQueries({ queryKey: reportKeys.all })
    },
  })
}
