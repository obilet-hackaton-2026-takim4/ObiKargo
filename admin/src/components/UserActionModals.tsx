import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useRef, useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { AdminUser, Role, SetUserPasswordRequest, SetUserRolesRequest } from '../api/types'
import { mutationErrorMessage } from '../lib/errors'
import { roleLabel } from '../lib/roles'
import { Field } from './ui/Field'
import { Modal } from './ui/Modal'

/** Minimum password length the API accepts. */
const MIN_PASSWORD_LENGTH = 8

const ERROR_CLASS = 'rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700'

interface UserActionModalProps {
  user: AdminUser
  onClose: () => void
  /** Receives the Turkish success message once the API has accepted the change. */
  onSuccess: (message: string) => void
}

interface ChangeRoleModalProps extends UserActionModalProps {
  /** Roles that may be given to this user, filtered by the same rule as the create form. */
  roles: Role[]
}

/**
 * Sets a new password for a user without asking for the old one. The sessions the user already has stay open:
 * the password is not part of the token.
 */
export function ResetPasswordModal({ user, onClose, onSuccess }: UserActionModalProps) {
  const [password, setPassword] = useState('')
  const [confirmation, setConfirmation] = useState('')
  // Errors appear after the first submit attempt and then follow the typing.
  const [attempted, setAttempted] = useState(false)
  const passwordInput = useRef<HTMLInputElement>(null)
  const confirmationInput = useRef<HTMLInputElement>(null)

  const passwordError = !password
    ? 'Yeni parola zorunludur.'
    : password.length < MIN_PASSWORD_LENGTH
      ? `Yeni parola en az ${MIN_PASSWORD_LENGTH} karakter olmalıdır.`
      : null
  const confirmationError = confirmation === password ? null : 'Parolalar eşleşmiyor.'

  const resetMutation = useMutation({
    mutationFn: (body: SetUserPasswordRequest) => api.put<void>(`/api/admin/users/${user.id}/password`, body),
    onSuccess: () => onSuccess(`Parola güncellendi. ${user.fullName} yeni parolayla giriş yapabilir.`),
  })

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setAttempted(true)
    if (passwordError) {
      passwordInput.current?.focus()
      return
    }
    if (confirmationError) {
      confirmationInput.current?.focus()
      return
    }
    resetMutation.mutate({ newPassword: password })
  }

  return (
    <Modal
      open
      onClose={onClose}
      title="Parolayı sıfırla"
      description={`${user.fullName} için yeni parola belirleyin.`}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Vazgeç
          </button>
          <button type="submit" form="user-password-form" className="btn btn-primary" disabled={resetMutation.isPending}>
            {resetMutation.isPending ? 'Kaydediliyor…' : 'Parolayı güncelle'}
          </button>
        </>
      }
    >
      {/* noValidate: the messages below are Turkish on purpose, the browser's own validation would speak its own language. */}
      <form id="user-password-form" onSubmit={submit} noValidate className="space-y-4">
        <Field label="Yeni parola" htmlFor="user-new-password" hint={`En az ${MIN_PASSWORD_LENGTH} karakter.`} error={attempted ? passwordError : null}>
          <input
            ref={passwordInput}
            id="user-new-password"
            type="password"
            required
            maxLength={200}
            autoComplete="new-password"
            aria-invalid={attempted && passwordError ? true : undefined}
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            disabled={resetMutation.isPending}
            className="field-input"
          />
        </Field>
        <Field label="Yeni parola (tekrar)" htmlFor="user-new-password-confirm" error={attempted ? confirmationError : null}>
          <input
            ref={confirmationInput}
            id="user-new-password-confirm"
            type="password"
            required
            maxLength={200}
            autoComplete="new-password"
            aria-invalid={attempted && confirmationError ? true : undefined}
            value={confirmation}
            onChange={(e) => setConfirmation(e.target.value)}
            disabled={resetMutation.isPending}
            className="field-input"
          />
        </Field>
        {resetMutation.isError && (
          <p role="alert" className={ERROR_CLASS}>
            {mutationErrorMessage(resetMutation.error)}
          </p>
        )}
      </form>
    </Modal>
  )
}

/** Replaces the role of a user. The panel gives one role, so the request carries exactly the selected one. */
export function ChangeRoleModal({ user, roles, onClose, onSuccess }: ChangeRoleModalProps) {
  const queryClient = useQueryClient()
  // Starts on the user's current role. A role that may not be given to this user falls back to the last allowed
  // one, as in the create form.
  const [roleName, setRoleName] = useState(() => user.roles.find((name) => roles.some((role) => role.name === name)) ?? '')
  const effectiveRole = roles.some((role) => role.name === roleName) ? roleName : (roles[roles.length - 1]?.name ?? '')

  const roleMutation = useMutation({
    mutationFn: (role: string) =>
      api.put<AdminUser>(`/api/admin/users/${user.id}/roles`, { roles: [role] } satisfies SetUserRolesRequest),
    onSuccess: async (_updated, role) => {
      await queryClient.invalidateQueries({ queryKey: ['admin', 'users'] })
      onSuccess(`${user.fullName} adlı kullanıcının rolü ${roleLabel(role)} olarak güncellendi.`)
    },
  })

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    roleMutation.mutate(effectiveRole)
  }

  return (
    <Modal
      open
      onClose={onClose}
      title="Rolü değiştir"
      description={`${user.fullName} adlı kullanıcının yeni rolünü seçin.`}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Vazgeç
          </button>
          <button type="submit" form="user-role-form" className="btn btn-primary" disabled={roleMutation.isPending || !effectiveRole}>
            {roleMutation.isPending ? 'Kaydediliyor…' : 'Rolü güncelle'}
          </button>
        </>
      }
    >
      <form id="user-role-form" onSubmit={submit} className="space-y-4">
        <Field
          label="Rol"
          htmlFor="user-new-role"
          hint={user.roles.length > 1 ? 'Kullanıcının diğer rolleri kaldırılır.' : undefined}
        >
          <select
            id="user-new-role"
            required
            value={effectiveRole}
            onChange={(e) => setRoleName(e.target.value)}
            disabled={roleMutation.isPending}
            className="field-input"
          >
            {roles.map((role) => (
              <option key={role.id} value={role.name}>
                {roleLabel(role.name)}
              </option>
            ))}
          </select>
        </Field>
        {roleMutation.isError && (
          <p role="alert" className={ERROR_CLASS}>
            {mutationErrorMessage(roleMutation.error)}
          </p>
        )}
      </form>
    </Modal>
  )
}
