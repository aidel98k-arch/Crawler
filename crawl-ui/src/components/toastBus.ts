export interface ToastItem {
  id: number
  message: string
}

const listeners = new Set<(t: ToastItem) => void>()
let nextId = 0

export function showToast(message: string) {
  const t = { id: nextId++, message }
  listeners.forEach(fn => fn(t))
}

export function subscribeToast(fn: (t: ToastItem) => void): () => void {
  listeners.add(fn)
  return () => void listeners.delete(fn)
}
