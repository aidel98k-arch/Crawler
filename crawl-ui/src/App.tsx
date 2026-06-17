import { Routes, Route } from 'react-router-dom'
import Layout from './components/Layout'
import NewCrawlPage from './pages/NewCrawlPage'
import HistoryPage from './pages/HistoryPage'
import JobDetailsPage from './pages/JobDetailsPage'

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<NewCrawlPage />} />
        <Route path="jobs/:jobId" element={<JobDetailsPage />} />
        <Route path="history" element={<HistoryPage />} />
      </Route>
    </Routes>
  )
}
