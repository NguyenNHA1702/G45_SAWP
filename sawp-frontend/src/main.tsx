import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.tsx'
import { startDevClockSync, syncDevClock } from './utils/date'

const mount = () => {
  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      <App />
    </StrictMode>,
  )
}

if (import.meta.env.DEV) {
  void syncDevClock().finally(mount)
  startDevClockSync()
} else {
  mount()
}
