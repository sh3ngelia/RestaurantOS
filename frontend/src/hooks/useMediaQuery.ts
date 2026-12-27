import { useCallback, useSyncExternalStore } from 'react'

/** Whether a media query matches, kept up to date. For behaviour that differs by screen; looks belong in CSS. */
export function useMediaQuery(query: string) {
  const subscribe = useCallback(
    (onChange: () => void) => {
      const list = window.matchMedia(query)
      list.addEventListener('change', onChange)
      return () => list.removeEventListener('change', onChange)
    },
    [query],
  )
  return useSyncExternalStore(subscribe, () => window.matchMedia(query).matches)
}

/** Below the md breakpoint, where a screen shows one thing at a time. */
export const usePhone = () => useMediaQuery('(width < 48rem)')

/** The same screens as the `touch` variant in index.css. */
export const useTouchLayout = () => useMediaQuery('(width < 64rem), (pointer: coarse)')
