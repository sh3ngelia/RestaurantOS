import { filterChipClass } from '@/lib/controls'
import { cn } from '@/lib/utils'
import type { CourseChoice } from '../courses'

interface CoursePickerProps {
  /** For screen readers: "Course for Khinkali". */
  label: string
  choices: readonly CourseChoice[]
  /** The course they are in now; null while they are in several. */
  value: number | null
  onPick: (course: number) => void
  className?: string
}

/** Where an unsent item goes, one tap per choice. */
export function CoursePicker({ label, choices, value, onPick, className }: CoursePickerProps) {
  return (
    <div role="group" aria-label={label} className={cn('flex flex-wrap gap-1.5', className)}>
      {choices.map((choice) => (
        <button
          key={choice.course}
          type="button"
          aria-pressed={choice.course === value}
          onClick={() => choice.course !== value && onPick(choice.course)}
          className={filterChipClass(choice.course === value, 'px-2')}
        >
          {choice.label}
        </button>
      ))}
    </div>
  )
}
