import { useState, useEffect, useCallback } from 'react'

interface ToastItem { id: number; message: string }

const listeners = new Set<(t: ToastItem) => void>()
let nextId = 0

export function showToast(message: string) {
  const t = { id: nextId++, message }
  listeners.forEach(fn => fn(t))
}

export function ToastContainer() {
  const [toasts, setToasts] = useState<ToastItem[]>([])

  const add = useCallback((t: ToastItem) => {
    setToasts(p => [...p, t])
    setTimeout(() => setToasts(p => p.filter(x => x.id !== t.id)), 4000)
  }, [])

  useEffect(() => {
    listeners.add(add)
    return () => void listeners.delete(add)
  }, [add])

  if (!toasts.length) return null

  return (
    <div className="fixed bottom-4 right-4 z-50 flex flex-col gap-2 max-w-sm">
      {toasts.map(t => (
        <div
          key={t.id}
          className="flex items-start gap-3 bg-red-600 text-white text-sm px-4 py-3 rounded-lg shadow-lg"
        >
          <span className="flex-1">{t.message}</span>
          <button
            onClick={() => setToasts(p => p.filter(x => x.id !== t.id))}
            className="flex-shrink-0 text-white/70 hover:text-white text-lg leading-none"
            aria-label="Dismiss"
          >
            ×
          </button>
        </div>
      ))}
    </div>
  )
}
