import { render } from '@testing-library/react'
import { I18nextProvider } from 'react-i18next'
import { afterEach } from 'vitest'
import App from '../App'
import { AuthProvider } from '../auth/AuthContext'
import i18n from '../i18n/i18n'
import { createAppRouter } from '../routes/AppRouter'

let router: ReturnType<typeof createAppRouter> | undefined

afterEach(() => {
  router?.dispose()
  router = undefined
})

export function renderTestApp() {
  router = createAppRouter()
  return render(
    <I18nextProvider i18n={i18n}>
      <AuthProvider><App router={router} /></AuthProvider>
    </I18nextProvider>,
  )
}
