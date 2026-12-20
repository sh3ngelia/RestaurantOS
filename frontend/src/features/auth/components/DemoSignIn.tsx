import { useId, useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { LoaderCircle } from 'lucide-react'
import { useLocation, useNavigate } from 'react-router'
import { toast } from 'sonner'

import { authApi } from '@/api/auth'
import { getErrorMessage } from '@/api/errors'
import { Button } from '@/components/ui/button'
import type { Role } from '@/config/roles'
import type { LoginLocationState } from '../ProtectedRoute'
import { safeRedirect } from '../redirect'
import { useAuth } from '../useAuth'
import { SlowServerNote } from './SlowServerNote'

const DEMO_ROLES: Role[] = ['Manager', 'Host', 'Waiter', 'Kitchen', 'Bar', 'Accountant']

export function DemoSignIn() {
  const { signIn } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const headingId = useId()
  const [signInError, setSignInError] = useState<string | null>(null)

  const demo = useMutation({ mutationFn: authApi.demo })
  const error = signInError ?? (demo.error ? getErrorMessage(demo.error) : null)

  function tryRole(role: Role) {
    setSignInError(null)
    demo.mutate(role, {
      onSuccess: (response) => {
        try {
          const session = signIn(response)
          toast.success(`Signed in as ${session.fullName}`)
          navigate(safeRedirect((location.state as LoginLocationState | null)?.from), { replace: true })
        } catch (signInFailure) {
          setSignInError(getErrorMessage(signInFailure))
        }
      },
    })
  }

  return (
    <section aria-labelledby={headingId} className="w-full max-w-sm rounded-md border border-border bg-card p-6">
      <h2 id={headingId} className="text-lg font-semibold">
        Try the demo
      </h2>
      <p className="mt-1 text-sm text-muted-foreground">Sign in as any role with one click, no password needed.</p>

      <div className="mt-5 grid grid-cols-2 gap-2 sm:grid-cols-3">
        {DEMO_ROLES.map((role) => {
          const pending = demo.isPending && demo.variables === role
          return (
            <Button
              key={role}
              type="button"
              variant="outline"
              disabled={demo.isPending}
              aria-busy={pending}
              onClick={() => tryRole(role)}
            >
              {pending && <LoaderCircle className="animate-spin" aria-hidden="true" />}
              {role}
            </Button>
          )
        })}
      </div>

      {demo.isPending && <SlowServerNote className="mt-3" />}
      {error && (
        <p role="alert" className="mt-3 text-[13px] text-destructive">
          {error}
        </p>
      )}

      <p className="mt-4 text-[13px] text-muted-foreground">
        To see live updates, open a second role in a private window or another browser.
      </p>
    </section>
  )
}
