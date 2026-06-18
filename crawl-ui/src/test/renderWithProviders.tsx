import type { ReactElement } from 'react'
import { render } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter, Routes, Route, useLocation } from 'react-router-dom'

/** Renders the current pathname into the DOM so tests can assert navigation. */
function LocationDisplay() {
  const location = useLocation()
  return <div data-testid="location-display">{location.pathname}</div>
}

/**
 * Renders a component inside the same providers the real app uses (TanStack Query +
 * React Router), so pages that call useQuery/useMutation/useNavigate/useParams work.
 *
 * - `route` is the initial URL (use this to supply route params, e.g. /jobs/abc).
 * - `path` is the route pattern the component is mounted at (default `*`).
 * Retries are disabled so an intentionally-failing mocked request rejects immediately.
 */
export function renderWithProviders(
  ui: ReactElement,
  { route = '/', path = '*' }: { route?: string; path?: string } = {},
) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  })

  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[route]}>
        <LocationDisplay />
        <Routes>
          <Route path={path} element={ui} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}
