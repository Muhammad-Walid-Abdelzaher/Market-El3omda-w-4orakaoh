import CashierPage from './pos/CashierPage'
import { StorageApp } from './routes/index'
import './styles.css'

export default function App() {
  const isStorageRoute =
    typeof window !== 'undefined' && window.location.pathname === '/storage'

  if (isStorageRoute) {
    return <StorageApp />
  }

  return <CashierPage />
}
