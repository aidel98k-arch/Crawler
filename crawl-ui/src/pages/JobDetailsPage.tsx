import { useParams, useNavigate } from 'react-router-dom'
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { getJob, cancelJob, getJobTree } from '../api/jobs'
import type { JobStatus } from '../api/types'
import PageTreeView from '../components/PageTreeView'

const TERMINAL = new Set<JobStatus>(['Completed', 'Failed', 'Canceled'])

const STATUS_BADGE: Record<JobStatus, string> = {
  Pending:   'bg-yellow-100 text-yellow-800',
  Running:   'bg-blue-100   text-blue-800',
  Completed: 'bg-green-100  text-green-800',
  Failed:    'bg-red-100    text-red-800',
  Canceled:  'bg-gray-100   text-gray-600',
}

function fmt(iso: string | null): string {
  if (!iso) return '—'
  return new Date(iso).toLocaleString()
}

export default function JobDetailsPage() {
  const { jobId } = useParams<{ jobId: string }>()
  const navigate = useNavigate()
  const qc = useQueryClient()

  const { data: job, isLoading, isError } = useQuery({
    queryKey: ['job', jobId],
    queryFn: () => getJob(jobId!),
    refetchInterval: query => {
      const status = query.state.data?.status
      return status && TERMINAL.has(status) ? false : 2000
    },
  })

  const { data: tree, isLoading: treeLoading, isError: treeError } = useQuery({
    queryKey: ['jobTree', jobId],
    queryFn: () => getJobTree(jobId!),
    enabled: job?.status === 'Completed',
    staleTime: Infinity,
  })

  const cancel = useMutation({
    mutationFn: () => cancelJob(jobId!),
    onSuccess: () => Promise.all([
      qc.invalidateQueries({ queryKey: ['job', jobId] }),
      qc.invalidateQueries({ queryKey: ['jobs'] }),
    ]),
  })

  if (isLoading) return <LoadingSkeleton />

  if (isError || !job) {
    return (
      <div className="max-w-2xl mx-auto mt-12 px-4">
        <p className="text-red-600 text-sm">Job not found or API error.</p>
        <button
          onClick={() => navigate('/')}
          className="mt-3 text-sm text-blue-600 underline"
        >
          Back to New Crawl
        </button>
      </div>
    )
  }

  const isActive = !TERMINAL.has(job.status)

  return (
    <div className="max-w-3xl mx-auto px-4 py-8 space-y-6">

      {/* Header */}
      <div className="space-y-1">
        <div className="flex items-start gap-3">
          <h1
            className="text-lg font-semibold text-gray-800 break-all flex-1"
            title={job.url}
          >
            {job.url}
          </h1>
          <span
            className={`px-2 py-0.5 text-xs font-medium rounded-full whitespace-nowrap flex-shrink-0 ${STATUS_BADGE[job.status]}`}
          >
            {job.status}
          </span>
        </div>
        <p className="text-xs text-gray-400">Job ID: {job.jobId}</p>
      </div>

      {/* Timestamps */}
      <dl className="grid grid-cols-1 sm:grid-cols-3 gap-4 text-sm">
        {([
          ['Created',   fmt(job.createdAt)],
          ['Started',   fmt(job.startedAt)],
          ['Completed', fmt(job.completedAt)],
        ] as [string, string][]).map(([label, value]) => (
          <div key={label}>
            <dt className="text-xs text-gray-500 mb-0.5">{label}</dt>
            <dd className="font-medium text-gray-800">{value}</dd>
          </div>
        ))}
      </dl>

      {/* Running state */}
      {job.status === 'Running' && (
        <div className="space-y-2">
          <div className="h-2 bg-gray-200 rounded-full overflow-hidden">
            <div className="h-full w-1/3 bg-blue-500 rounded-full animate-slide" />
          </div>
          <p className="text-sm text-gray-600">
            Pages crawled: <span className="font-medium text-gray-800">{job.pagesCrawled}</span>
          </p>
        </div>
      )}

      {/* Pending state */}
      {job.status === 'Pending' && (
        <p className="text-sm text-gray-500 italic">
          Waiting for a worker to pick up this job…
        </p>
      )}

      {/* Failed state */}
      {job.status === 'Failed' && (
        <div className="rounded-md bg-red-50 border border-red-200 px-4 py-3 text-sm text-red-700">
          <span className="font-medium">Crawl failed: </span>
          {job.failureReason ?? 'Unknown error'}
        </div>
      )}

      {/* Canceled state */}
      {job.status === 'Canceled' && (
        <div className="rounded-md bg-gray-50 border border-gray-200 px-4 py-3 text-sm text-gray-500">
          This crawl was canceled.
        </div>
      )}

      {/* Cancel button */}
      {isActive && (
        <div>
          {cancel.isError && (
            <p className="mb-2 text-xs text-red-600">
              Failed to cancel — the job may have already finished.
            </p>
          )}
          <button
            onClick={() => cancel.mutate()}
            disabled={cancel.isPending}
            className="rounded-md border border-red-300 px-4 py-2 text-sm text-red-600 hover:bg-red-50 disabled:opacity-50 transition-colors"
          >
            {cancel.isPending ? 'Canceling…' : 'Cancel Job'}
          </button>
        </div>
      )}

      {/* Completed state — tree */}
      {job.status === 'Completed' && (
        <div>
          <h2 className="text-base font-medium text-gray-700 mb-3">
            Page Tree{' '}
            <span className="text-xs font-normal text-gray-500">
              ({job.pagesCrawled} pages)
            </span>
          </h2>
          {treeLoading && (
            <div className="animate-pulse h-32 bg-gray-100 rounded-md" />
          )}
          {treeError && (
            <p className="text-sm text-red-500">Failed to load page tree.</p>
          )}
          {tree?.root && <PageTreeView root={tree.root} />}
        </div>
      )}

    </div>
  )
}

function LoadingSkeleton() {
  return (
    <div className="max-w-3xl mx-auto px-4 py-8 space-y-4 animate-pulse">
      <div className="h-6 bg-gray-200 rounded w-3/4" />
      <div className="h-3 bg-gray-200 rounded w-40" />
      <div className="grid grid-cols-3 gap-4 mt-4">
        {[1, 2, 3].map(i => <div key={i} className="h-10 bg-gray-200 rounded" />)}
      </div>
    </div>
  )
}
