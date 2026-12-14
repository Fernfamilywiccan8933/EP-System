import { RouterProvider } from 'react-router-dom'
import type { createAppRouter } from './routes/AppRouter'
import './styles/foundation.css'
import './styles/tenders.css'

export default function App({ router }: { router: ReturnType<typeof createAppRouter> }) {
  return <RouterProvider router={router} />
}
