import { formatRestaurantTime } from '@/lib/dates'
import { cn } from '@/lib/utils'

/** On whatever was added after the first send, until someone starts it. */
export function NewTag({ sentAt, className }: { sentAt: string; className?: string }) {
  return (
    <span
      className={cn(
        'inline-block rounded-sm bg-status-attention px-1 text-xs leading-4.5 font-bold whitespace-nowrap text-primary-foreground tabular-nums',
        className,
      )}
    >
      NEW {formatRestaurantTime(new Date(sentAt))}
    </span>
  )
}
