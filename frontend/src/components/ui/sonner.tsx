import { Toaster as Sonner, type ToasterProps } from 'sonner'

import { useTheme } from '@/components/theme/useTheme'
import { useMediaQuery } from '@/hooks/useMediaQuery'

// Over the top bar on phones and tablets: the bottom has the action bar or the ticket's Send button.
const TOP_OFFSET = { top: 'calc(0.375rem + env(safe-area-inset-top))', right: 12, left: 12 }

function Toaster(props: ToasterProps) {
  const { theme } = useTheme()
  const atTop = useMediaQuery('(width < 64rem)')

  return (
    <Sonner
      theme={theme}
      position={atTop ? 'top-center' : 'bottom-right'}
      offset={atTop ? TOP_OFFSET : 20}
      mobileOffset={TOP_OFFSET}
      toastOptions={{
        classNames: {
          toast:
            'group rounded-md! border! border-border-strong! bg-popover! text-popover-foreground! shadow-none! font-sans! max-lg:py-2.5!',
          title: 'text-sm! font-medium!',
          description: 'text-[13px]! text-muted-foreground!',
          actionButton: 'touch:h-11! touch:px-4!',
          icon: '[&_svg]:text-foreground!',
          error: '[&_[data-icon]_svg]:text-destructive!',
        },
      }}
      {...props}
    />
  )
}

export { Toaster }
