import { describe, it, expect, vi, beforeEach } from 'vitest'
import { screen } from '@testing-library/react'
import { renderWithProviders } from '../test/renderWithProviders'
import JobDetailsPage from './JobDetailsPage'
import { getJob, getJobTree, cancelJob } from '../api/jobs'
import type { JobStatus, JobSummary } from '../api/types'

vi.mock('../api/jobs', () => ({
  getJob: vi.fn(),
  getJobTree: vi.fn(),
  cancelJob: vi.fn(),
}))

const getJobMock = vi.mocked(getJob)
const getJobTreeMock = vi.mocked(getJobTree)
const cancelJobMock = vi.mocked(cancelJob)

function job(status: JobStatus): JobSummary {
  return {
    jobId: 'abc', url: 'http://example.com', status,
    createdAt: '2026-06-18T10:00:00Z', startedAt: null, completedAt: null,
    failureReason: null, pagesCrawled: 3,
  }
}

function renderAt() {
  return renderWithProviders(<JobDetailsPage />, { route: '/jobs/abc', path: '/jobs/:jobId' })
}

describe('JobDetailsPage', () => {
  beforeEach(() => {
    getJobMock.mockReset()
    getJobTreeMock.mockReset()
    cancelJobMock.mockReset()
    getJobTreeMock.mockResolvedValue({ jobId: 'abc', root: { pageId: '1', url: 'http://example.com', domainLinkRatio: 1, children: [] } })
  })

  it('renders the status badge for the job', async () => {
    getJobMock.mockResolvedValue(job('Running'))
    renderAt()
    expect(await screen.findByText('Running')).toBeInTheDocument()
  })

  it('shows the Cancel button for an active (Running) job', async () => {
    getJobMock.mockResolvedValue(job('Running'))
    renderAt()
    expect(await screen.findByRole('button', { name: /cancel job/i })).toBeInTheDocument()
  })

  it('hides the Cancel button for a terminal (Completed) job', async () => {
    getJobMock.mockResolvedValue(job('Completed'))
    renderAt()
    // Wait for the completed view (the Page Tree heading) before asserting absence.
    expect(await screen.findByText(/page tree/i)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /cancel job/i })).not.toBeInTheDocument()
  })

  it('shows an error message when the job is not found', async () => {
    getJobMock.mockRejectedValue(new Error('404'))
    renderAt()
    expect(await screen.findByText(/job not found or api error/i)).toBeInTheDocument()
  })
})
