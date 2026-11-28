import type { ReactNode } from 'react'
import { Navigate } from 'react-router'
import { FullPageMessage } from '../components/FullPageMessage'
import { LOGIN_PATH } from './session'
import { useAuth } from './useAuth'

/** Renders its children only for a signed-in user; otherwise redirects to the login page. */
export function RequireAuth({ children }: { children: ReactNode }) {
  const { status, reloadUser, logout } = useAuth()

  if (status === 'anonymous') return <Navigate to={LOGIN_PATH} replace />
  if (status === 'loading') return <FullPageMessage title="Yükleniyor…" />
  if (status === 'error') {
    return (
      <FullPageMessage
        title="Oturum bilgileri alınamadı"
        description="Sunucuya ulaşılamıyor olabilir. Birazdan tekrar deneyin."
        actions={[
          { label: 'Tekrar dene', onClick: reloadUser },
          { label: 'Çıkış yap', onClick: logout },
        ]}
      />
    )
  }
  return children
}
