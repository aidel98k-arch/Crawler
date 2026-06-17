import { NavLink, Outlet } from 'react-router-dom'

export default function Layout() {
  return (
    <div className="min-h-screen bg-gray-50">
      <nav className="bg-white border-b border-gray-200 px-6 py-3 flex gap-6 items-center">
        <span className="font-semibold text-gray-800 mr-4">Crawler</span>
        <NavLink
          to="/"
          end
          className={({ isActive }) =>
            isActive ? 'text-blue-600 font-medium' : 'text-gray-600 hover:text-gray-900'
          }
        >
          New Crawl
        </NavLink>
        <NavLink
          to="/history"
          className={({ isActive }) =>
            isActive ? 'text-blue-600 font-medium' : 'text-gray-600 hover:text-gray-900'
          }
        >
          History
        </NavLink>
      </nav>
      <main className="p-6">
        <Outlet />
      </main>
    </div>
  )
}
