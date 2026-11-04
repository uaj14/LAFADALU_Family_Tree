import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { useAuth } from '../context/AuthContext'
import { USE_MOCK } from '../api'
import { getRoleOverride, setRoleOverride, resetMockData } from '../api/mock'
import Logo from './Logo'
import { useToast } from '../context/ToastContext'

export default function Layout() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const toast = useToast()
  return (
    <div className="app">
      <div>
        <header className="topbar">
          <Link to="/trees" className="brand">
            <Logo /> LAFADALU
          </Link>
          {user && <nav aria-label="Main">
            <NavLink to="/trees" end>
              Your trees
            </NavLink>
          </nav>}
          <span className="spacer" />
          <span className="who">{user?.displayName}</span>
          {user ? <button
            className="btn btn-ghost btn-sm"
            onClick={async () => {
              try { await logout() }
              catch (error) { toast(error.message, 'error') }
              finally { navigate('/login') }
            }}
          >
            Sign out
          </button> : <Link className="btn btn-ghost btn-sm" to="/login" state={{ from: location.pathname + location.search }}>Sign in</Link>}
        </header>
        {USE_MOCK && <MockBar signedIn={Boolean(user)} />}
      </div>
      <Outlet />
    </div>
  )
}

// Development helper: only shown while running on the mock API.
function MockBar({ signedIn }) {
  return (
    <div className="mockbar">
      <strong>Mock API</strong>
      <span>Sample data, stored in this browser.</span>
      {signedIn && <label>
        Preview as{' '}
        <select
          defaultValue={getRoleOverride()}
          onChange={(e) => {
            setRoleOverride(e.target.value)
            location.reload()
          }}
        >
          <option value="">my real role</option>
          <option value="owner">owner</option>
          <option value="contributor">contributor</option>
          <option value="viewer">viewer</option>
        </select>
      </label>}
      <button
        onClick={() => {
          if (confirm('Reset all mock data to the sample family?')) {
            resetMockData()
            location.reload()
          }
        }}
      >
        Reset sample data
      </button>
    </div>
  )
}
