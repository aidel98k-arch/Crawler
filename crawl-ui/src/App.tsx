import { Routes, Route } from 'react-router-dom'
import Layout from './components/Layout'
import NewCrawlPage from './pages/NewCrawlPage'
import HistoryPage from './pages/HistoryPage'
import JobDetailsPage from './pages/JobDetailsPage'
import NotFoundPage from './pages/NotFoundPage'
import ErrorBoundary from './components/ErrorBoundary'

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<ErrorBoundary><NewCrawlPage /></ErrorBoundary>} />
        <Route path="jobs/:jobId" element={<ErrorBoundary><JobDetailsPage /></ErrorBoundary>} />
        <Route path="history" element={<ErrorBoundary><HistoryPage /></ErrorBoundary>} />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  )
}
