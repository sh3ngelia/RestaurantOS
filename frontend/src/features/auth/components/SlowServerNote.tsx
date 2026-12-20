import { useEffect, useState } from 'react'

import { cn } from '@/lib/utils'

const SLOW_AFTER_MS = 5_000

/** Mount while a sign-in request is pending. The free hosting tier sleeps when idle and needs time to start. */
export function SlowServerNote({ className }: { className?: string }) {
  const [slow, setSlow] = useState(false)

  useEffect(() => {
    const timer = window.setTimeout(() => setSlow(true), SLOW_AFTER_MS)
    return () => window.clearTimeout(timer)
  }, [])

  if (!slow) return null

  return (
    <p role="status" className={cn('text-[13px] text-muted-foreground', className)}>
      The free server is starting up. This can take up to a minute.
    </p>
  )
}
