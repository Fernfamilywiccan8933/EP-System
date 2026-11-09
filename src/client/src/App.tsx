import { useTranslation } from 'react-i18next'
import { LanguageSwitcher } from './components/LanguageSwitcher'
import './styles/foundation.css'

function App() {
  const { t } = useTranslation()

  return (
    <div className="foundation">
      <header className="foundation__header">
        <LanguageSwitcher />
      </header>
      <main className="foundation__main">
        <p className="foundation__badge" role="status">
          {t('app.foundationNotice')}
        </p>
        <h1 className="foundation__title">{t('app.title')}</h1>
        <p className="foundation__description">{t('app.description')}</p>
      </main>
    </div>
  )
}

export default App
