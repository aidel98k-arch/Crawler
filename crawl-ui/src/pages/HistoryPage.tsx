import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { listJobs } from '../api/jobs'
import type { JobStatus } from '../api/types'

const ALL_STATUSES: JobStatus[] = ['Pending', 'Running', 'Completed', 'Failed', 'Canceled']
const PAGE_SIZES = [10, 20, 50]

const STATUS_BADGE: Record<JobStatus, string> = {
  Pending:   'bg-yellow-100 text-yellow-800',
  Running:   'bg-blue-100   text-blue-800',
  Completed: 'bg-green-100  text-green-800',
  Failed:    'bg-red-100    text-red-800',
  Canceled:  'bg-gray-100   text-gray-600',
}

function fmtDate(iso: string | null): string {
  if (!iso) return '—'
  const date = new Date(iso)
  const diffMs = Date.now() - date.getTime()
  const diffMins = Math.floor(diffMs / 60_000)
  const diffHours = Math.floor(diffMins / 60)
  const diffDays = Math.floor(diffHours / 24)
  if (diffMins < 1) return 'just now'
  if (diffMins < 60) return `${diffMins}m ago`
  if (diffHours < 24) return `${diffHours}h ago`
  if (diffDays < 7) return `${diffDays}d ago`
  return date.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' })
}

function getPageNums(current: number, total: number): (number | '...')[] {
  if (total <= 7) return Array.from({ length: total }, (_, i) => i + 1)
  const pages: (number | '...')[] = [1]
  if (current > 3) pages.push('...')
  for (let i = Math.max(2, current - 1); i <= Math.min(total - 1, current + 1); i++) pages.push(i)
  if (current < total - 2) pages.push('...')
  pages.push(total)
  return pages
}

export default function HistoryPage() {
  const navigate = useNavigate()
  const [page, setPage] = useState(1)
  const [size, setSize] = useState(20)
  const [statusFilter, setStatusFilter] = useState<JobStatus | ''>('')

  function changeFilter(val: JobStatus | '') {
    setStatusFilter(val)
    setPage(1)
  }

  function changeSize(val: number) {
    setSize(val)
    setPage(1)
  }

  const { data, isLoading, isError } = useQuery({
    queryKey: ['jobs', page, size, statusFilter],
    queryFn: () => listJobs(page, size, statusFilter || undefined),
  })

  const totalPages = data ? Math.ceil(data.totalCount / size) : 0

  return (
    <div className="max-w-5xl mx-auto px-4 py-8 space-y-4">

      {/* Header + controls */}
      <div className="flex items-center justify-between gap-4 flex-wrap">
        <h1 className="text-xl font-semibold text-gray-800">Crawl History</h1>
        <div className="flex items-center gap-3">
          <select
            value={statusFilter}
            onChange={e => changeFilter(e.target.value as JobStatus | '')}
            className="text-sm border border-gray-300 rounded-md px-2 py-1.5 bg-white text-gray-700 focus:outline-none focus:ring-1 focus:ring-blue-500"
          >
            <option value="">All statuses</option>
            {ALL_STATUSES.map(s => <option key={s} value={s}>{s}</option>)}
          </select>
          <select
            value={size}
            onChange={e => changeSize(Number(e.target.value))}
            className="text-sm border border-gray-300 rounded-md px-2 py-1.5 bg-white text-gray-700 focus:outline-none focus:ring-1 focus:ring-blue-500"
          >
            {PAGE_SIZES.map(n => <option key={n} value={n}>{n} per page</option>)}
          </select>
        </div>
      </div>

      {/* Body */}
      {isLoading ? (
        <TableSkeleton />
      ) : isError ? (
        <p className="text-sm text-red-600">Failed to load jobs. Please try again.</p>
      ) : data?.items.length === 0 ? (
        <div className="text-center py-16 text-sm text-gray-500">
          {statusFilter ? `No ${statusFilter} jobs found.` : 'No crawl jobs yet.'}
        </div>
      ) : (
        <div className="overflow-x-auto rounded-lg border border-gray-200">
          <table className="min-w-full divide-y divide-gray-200 text-sm">
            <thead className="bg-gray-50">
              <tr>
                <th className="px-4 py-3 text-left font-medium text-gray-600 w-1/2">URL</th>
                <th className="px-4 py-3 text-left font-medium text-gray-600">Status</th>
                <th className="px-4 py-3 text-left font-medium text-gray-600 whitespace-nowrap">Created</th>
                <th className="px-4 py-3 text-left font-medium text-gray-600 whitespace-nowrap">Completed</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-gray-100 bg-white">
              {data!.items.map(job => (
                <tr
                  key={job.jobId}
                  onClick={() => navigate(`/jobs/${job.jobId}`)}
                  className="cursor-pointer hover:bg-gray-50 transition-colors"
                >
                  <td
                    className="px-4 py-3 text-gray-800 font-medium max-w-xs truncate"
                    title={job.url}
                  >
                    {job.url}
                  </td>
                  <td className="px-4 py-3">
                    <span className={`px-2 py-0.5 text-xs font-medium rounded-full ${STATUS_BADGE[job.status]}`}>
                      {job.status}
                    </span>
                  </td>
                  <td className="px-4 py-3 text-gray-600 whitespace-nowrap">{fmtDate(job.createdAt)}</td>
                  <td className="px-4 py-3 text-gray-600 whitespace-nowrap">{fmtDate(job.completedAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {/* Pagination */}
      {totalPages > 1 && (
        <div className="flex items-center justify-center gap-1 pt-2">
          <PgBtn onClick={() => setPage(p => p - 1)} disabled={page === 1}>← Prev</PgBtn>
          {getPageNums(page, totalPages).map((n, i) =>
            n === '...'
              ? <span key={`el-${i}`} className="px-2 text-gray-400 select-none">…</span>
              : <PgBtn key={n} onClick={() => setPage(n)} active={page === n}>{n}</PgBtn>
          )}
          <PgBtn onClick={() => setPage(p => p + 1)} disabled={page === totalPages}>Next →</PgBtn>
        </div>
      )}

    </div>
  )
}

function TableSkeleton() {
  return (
    <div className="overflow-x-auto rounded-lg border border-gray-200 animate-pulse">
      <table className="min-w-full divide-y divide-gray-200 text-sm">
        <thead className="bg-gray-50">
          <tr>
            <th className="px-4 py-3 w-1/2"><div className="h-3 bg-gray-200 rounded w-8" /></th>
            <th className="px-4 py-3"><div className="h-3 bg-gray-200 rounded w-12" /></th>
            <th className="px-4 py-3"><div className="h-3 bg-gray-200 rounded w-16" /></th>
            <th className="px-4 py-3"><div className="h-3 bg-gray-200 rounded w-20" /></th>
          </tr>
        </thead>
        <tbody className="divide-y divide-gray-100 bg-white">
          {Array.from({ length: 5 }).map((_, i) => (
            <tr key={i}>
              <td className="px-4 py-3"><div className="h-4 bg-gray-200 rounded w-3/4" /></td>
              <td className="px-4 py-3"><div className="h-5 bg-gray-200 rounded-full w-20" /></td>
              <td className="px-4 py-3"><div className="h-4 bg-gray-200 rounded w-16" /></td>
              <td className="px-4 py-3"><div className="h-4 bg-gray-200 rounded w-16" /></td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function PgBtn({
  children,
  onClick,
  disabled,
  active,
}: {
  children: React.ReactNode
  onClick: () => void
  disabled?: boolean
  active?: boolean
}) {
  return (
    <button
      onClick={onClick}
      disabled={disabled}
      className={`min-w-[36px] px-2 py-1 rounded text-sm transition-colors ${
        active
          ? 'bg-blue-600 text-white font-medium'
          : disabled
          ? 'text-gray-300 cursor-not-allowed'
          : 'text-gray-700 hover:bg-gray-100'
      }`}
    >
      {children}
    </button>
  )
}
