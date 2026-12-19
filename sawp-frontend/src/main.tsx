import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.tsx'
import { startServerClockSync, syncServerClock } from './utils/date'

const mount = () => {
  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      <App />
    </StrictMode>,
  )
}

// The Development clock can be moved at any moment, so a development build asks more often
const CLOCK_SYNC_INTERVAL_MS = import.meta.env.DEV ? 5_000 : 5 * 60_000

void syncServerClock().finally(mount)
startServerClockSync(CLOCK_SYNC_INTERVAL_MS)

// Development helpers (docs/dev-only-features.md); a production build replaces import.meta.env.DEV with false and
// leaves the module out
if (import.meta.env.DEV) {
  void import('./dev/tabFillPlaceholder').then((helpers) => helpers.installTabFillPlaceholder())
}
