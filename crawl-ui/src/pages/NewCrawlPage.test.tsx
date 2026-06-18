import { describe, it, expect, vi, beforeEach } from 'vitest'
import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { renderWithProviders } from '../test/renderWithProviders'
import NewCrawlPage from './NewCrawlPage'
import { createJob } from '../api/jobs'

// The API layer is mocked so no real network call is made.
vi.mock('../api/jobs', () => ({
  createJob: vi.fn(),
}))

const createJobMock = vi.mocked(createJob)

describe('NewCrawlPage', () => {
  beforeEach(() => createJobMock.mockReset())

  it('shows a validation error and does not submit when the URL is empty', async () => {
    const user = userEvent.setup()
    renderWithProviders(<NewCrawlPage />)

    await user.click(screen.getByRole('button', { name: /start crawl/i }))

    expect(screen.getByText(/enter a valid http\(s\) url/i)).toBeInTheDocument()
    expect(createJobMock).not.toHaveBeenCalled()
  })

  it('shows a validation error for a non-URL string', async () => {
    const user = userEvent.setup()
    renderWithProviders(<NewCrawlPage />)

    await user.type(screen.getByLabelText(/start url/i), 'not-a-url')
    await user.click(screen.getByRole('button', { name: /start crawl/i }))

    expect(screen.getByText(/enter a valid http\(s\) url/i)).toBeInTheDocument()
    expect(createJobMock).not.toHaveBeenCalled()
  })

  it('submits a valid URL and navigates to the job details route', async () => {
    createJobMock.mockResolvedValue({ jobId: 'abc-123' })
    const user = userEvent.setup()
    renderWithProviders(<NewCrawlPage />)

    await user.type(screen.getByLabelText(/start url/i), 'https://example.com')
    await user.click(screen.getByRole('button', { name: /start crawl/i }))

    await waitFor(() =>
      expect(createJobMock).toHaveBeenCalledWith({ url: 'https://example.com', maxDepth: 2 }),
    )
    await waitFor(() =>
      expect(screen.getByTestId('location-display')).toHaveTextContent('/jobs/abc-123'),
    )
  })
})
