import { Link } from 'react-router-dom'

export default function NotFoundPage() {
  return (
    <div className="max-w-lg mx-auto mt-24 px-4 text-center">
      <p className="text-6xl font-bold text-gray-200 mb-4">404</p>
      <h1 className="text-xl font-semibold text-gray-800 mb-2">Page not found</h1>
      <p className="text-sm text-gray-500 mb-6">
        The page you're looking for doesn't exist or was moved.
      </p>
      <Link
        to="/"
        className="inline-block rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white hover:bg-blue-700 transition-colors"
      >
        Go to Home
      </Link>
    </div>
  )
}
