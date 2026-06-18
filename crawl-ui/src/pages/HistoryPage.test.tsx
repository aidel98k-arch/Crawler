import { describe, it, expect, vi, beforeEach } from 'vitest'
import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { renderWithProviders } from '../test/renderWithProviders'
import HistoryPage from './HistoryPage'
import { listJobs } from '../api/jobs'
import type { JobHistory } from '../api/types'

vi.mock('../api/jobs', () => ({
  listJobs: vi.fn(),
}))

const listJobsMock = vi.mocked(listJobs)

const history: JobHistory = {
  page: 1,
  size: 20,
  totalCount: 2,
  items: [
    { jobId: 'job-1', url: 'http://a.example.com', status: 'Completed', createdAt: '2026-06-18T10:00:00Z', startedAt: null, completedAt: '2026-06-18T10:05:00Z', failureReason: null, pagesCrawled: 5 },
    { jobId: 'job-2', url: 'http://b.example.com', status: 'Running', createdAt: '2026-06-18T11:00:00Z', startedAt: null, completedAt: null, failureReason: null, pagesCrawled: 2 },
  ],
}

describe('HistoryPage', () => {
  beforeEach(() => listJobsMock.mockReset())

  it('renders a row per job from the list response', async () => {
    listJobsMock.mockResolvedValue(history)
    renderWithProviders(<HistoryPage />)

    expect(await screen.findByText('http://a.example.com')).toBeInTheDocument()
    expect(screen.getByText('http://b.example.com')).toBeInTheDocument()
  })

  it('requests the first page on load', async () => {
    listJobsMock.mockResolvedValue(history)
    renderWithProviders(<HistoryPage />)

    await waitFor(() => expect(listJobsMock).toHaveBeenCalled())
    expect(listJobsMock).toHaveBeenCalledWith(1, 20, undefined)
  })

  it('navigates to the job details route when a row is clicked', async () => {
    listJobsMock.mockResolvedValue(history)
    const user = userEvent.setup()
    renderWithProviders(<HistoryPage />)

    await user.click(await screen.findByText('http://a.example.com'))

    expect(screen.getByTestId('location-display')).toHaveTextContent('/jobs/job-1')
  })
})
