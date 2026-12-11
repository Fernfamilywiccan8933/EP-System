import { useEffect, useState } from 'react'

type RequestState<T> = { status: 'loading' } | { status: 'loaded'; data: T } | { status: 'failed'; error: unknown }

export function useTenderRequest<T>(load: (signal: AbortSignal) => Promise<T>) {
  const [state, setState] = useState<RequestState<T>>({ status: 'loading' })
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    void load(controller.signal).then(
      (data) => { if (!controller.signal.aborted) setState({ status: 'loaded', data }) },
      (error: unknown) => { if (!controller.signal.aborted) setState({ status: 'failed', error }) },
    )
    return () => controller.abort()
  }, [attempt, load])

  return {
    state,
    retry: () => {
      setState({ status: 'loading' })
      setAttempt((value) => value + 1)
    },
  }
}
