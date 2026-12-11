import { useEffect, useState } from 'react'

type RequestState<T> = { status: 'loading' } | { status: 'loaded'; data: T } | { status: 'failed'; error: unknown }

export function useApiRequest<T>(load: (signal: AbortSignal) => Promise<T>) {
  const [response, setResponse] = useState<{ load: typeof load; attempt: number; result: RequestState<T> }>()
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    const finish = (result: RequestState<T>) => {
      if (!controller.signal.aborted) setResponse({ load, attempt, result })
    }
    void load(controller.signal).then(
      (data) => finish({ status: 'loaded', data }),
      (error: unknown) => finish({ status: 'failed', error }),
    )
    return () => controller.abort()
  }, [attempt, load])

  const state: RequestState<T> = response?.load === load && response.attempt === attempt
    ? response.result
    : { status: 'loading' }
  return { state, retry: () => setAttempt((value) => value + 1) }
}
