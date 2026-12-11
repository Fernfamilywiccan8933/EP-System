import { useEffect, useState } from 'react'

export function useTenderClock(active = true) {
  const [now, setNow] = useState(Date.now)

  useEffect(() => {
    if (!active) return
    const timer = window.setInterval(() => setNow(Date.now()), 1_000)
    return () => window.clearInterval(timer)
  }, [active])

  return now
}
