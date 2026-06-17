import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation } from '@tanstack/react-query'
import { createJob } from '../api/jobs'

function isValidUrl(value: string): boolean {
  try {
    const u = new URL(value)
    return u.protocol === 'http:' || u.protocol === 'https:'
  } catch {
    return false
  }
}

export default function NewCrawlPage() {
  const navigate = useNavigate()
  const [url, setUrl] = useState('')
  const [maxDepth, setMaxDepth] = useState(2)
  const [touched, setTouched] = useState(false)

  const urlError = touched && !isValidUrl(url) ? 'Enter a valid http(s) URL' : null

  const mutation = useMutation({
    mutationFn: () => createJob({ url, maxDepth }),
    onSuccess: ({ jobId }) => navigate(`/jobs/${jobId}`),
  })

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault()
    setTouched(true)
    if (!isValidUrl(url)) return
    mutation.mutate()
  }

  return (
    <div className="max-w-lg mx-auto mt-16 px-4">
      <h1 className="text-2xl font-semibold text-gray-800 mb-8">New Crawl</h1>

      <form onSubmit={handleSubmit} noValidate className="space-y-6">
        <div>
          <label htmlFor="url" className="block text-sm font-medium text-gray-700 mb-1">
            Start URL
          </label>
          <input
            id="url"
            type="url"
            value={url}
            onChange={e => setUrl(e.target.value)}
            onBlur={() => setTouched(true)}
            placeholder="https://example.com"
            className={`w-full rounded-md border px-3 py-2 text-sm shadow-sm focus:outline-none focus:ring-2 focus:ring-blue-500 ${
              urlError ? 'border-red-400' : 'border-gray-300'
            }`}
          />
          {urlError && <p className="mt-1 text-xs text-red-600">{urlError}</p>}
        </div>

        <div>
          <label htmlFor="maxDepth" className="block text-sm font-medium text-gray-700 mb-1">
            Max Depth
          </label>
          <select
            id="maxDepth"
            value={maxDepth}
            onChange={e => setMaxDepth(Number(e.target.value))}
            className="w-full rounded-md border border-gray-300 px-3 py-2 text-sm shadow-sm focus:outline-none focus:ring-2 focus:ring-blue-500"
          >
            {[1, 2, 3, 4, 5].map(d => (
              <option key={d} value={d}>{d}</option>
            ))}
          </select>
        </div>

        {mutation.isError && (
          <p className="text-sm text-red-600">
            Failed to start crawl. Check the API is running and try again.
          </p>
        )}

        <button
          type="submit"
          disabled={mutation.isPending}
          className="w-full rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white hover:bg-blue-700 disabled:opacity-50 transition-colors"
        >
          {mutation.isPending ? 'Starting…' : 'Start Crawl'}
        </button>
      </form>
    </div>
  )
}
