import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { I18nextProvider } from 'react-i18next'
import App from './App.tsx'
import { AuthProvider } from './auth/AuthContext.tsx'
import i18n from './i18n/i18n'
import { createAppRouter } from './routes/AppRouter'
import './styles/global.css'

const router = createAppRouter()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <I18nextProvider i18n={i18n}>
      <AuthProvider>
        <App router={router} />
      </AuthProvider>
    </I18nextProvider>
  </StrictMode>,
)
