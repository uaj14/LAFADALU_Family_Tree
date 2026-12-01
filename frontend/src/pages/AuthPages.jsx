import { useState } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom'
import { useAuth } from '../context/AuthContext'
import { fieldError, USE_MOCK } from '../api'
import Field from '../components/Field'
import Logo from '../components/Logo'
import { FormError } from '../components/States'

function AuthFrame({ children }) {
  return (
    <div className="auth">
      <div className="auth-art">
        <ArtLines />
        <blockquote>Every family has a shape. Draw yours together.</blockquote>
        <p>Add relatives, connect them, and see how everyone is related — cousins, in-laws and all.</p>
      </div>
      <main className="auth-form">
        <Link to="/" className="brand">
          <span style={{ color: 'var(--accent)' }}><Logo size={26} /></span> LAFADALU
        </Link>
        {children}
      </main>
    </div>
  )
}

// Decorative pedigree lines for the sign-in panel.
function ArtLines() {
  const rows = [
    { y: 90, xs: [180, 420] },
    { y: 230, xs: [110, 250, 350, 490] },
    { y: 370, xs: [70, 150, 230, 310, 390, 470, 550] },
  ]
  return (
    <svg className="lines" viewBox="0 0 620 520" preserveAspectRatio="xMidYMin slice" aria-hidden="true">
      <g stroke="#3d5468" strokeWidth="2" fill="none">
        <path d="M180 90H420M300 90V160M110 160H490M110 160V230M250 160V230M350 160V230M490 160V230" />
        <path d="M110 230V300H190V370M150 300V370M70 300H230M70 300V370M230 300V370" />
        <path d="M350 230V300M490 300V370M310 300H550M310 300V370M390 300V370M470 300V370M550 300V370M350 300V300" />
        <path d="M250 230H350" stroke="#a35c6e" />
      </g>
      {rows.flatMap((r) =>
        r.xs.map((x) => <circle key={`${r.y}-${x}`} cx={x} cy={r.y} r="11" fill="#1d2b3a" stroke="#8fc2ae" strokeWidth="2" />),
      )}
    </svg>
  )
}

export function LoginPage() {
  const { login, status } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [form, setForm] = useState({ email: USE_MOCK ? 'demo@lafadalu.test' : '', password: USE_MOCK ? 'demo1234' : '' })
  const [error, setError] = useState(null)
  const [pending, setPending] = useState(false)
  const to = location.state?.from || '/trees'

  if (status === 'signed-in') return <Navigate to={to} replace />

  const submit = async (e) => {
    e.preventDefault()
    setPending(true)
    setError(null)
    try {
      await login(form)
      navigate(to, { replace: true })
    } catch (err) {
      setError(err)
    } finally {
      setPending(false)
    }
  }

  return (
    <AuthFrame>
      <div>
        <h1>Sign in</h1>
        {USE_MOCK && <p className="muted small" style={{ marginTop: '0.4rem' }}>Demo account is filled in for you.</p>}
      </div>
      <form className="form-grid" onSubmit={submit} noValidate>
        <FormError error={error} />
        <Field label="Email" error={fieldError(error, 'email')}>
          {(p) => <input {...p} className="input" type="email" autoComplete="email" required value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} />}
        </Field>
        <Field label="Password" error={fieldError(error, 'password')}>
          {(p) => <input {...p} className="input" type="password" autoComplete="current-password" required value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} />}
        </Field>
        <button className="btn btn-primary" disabled={pending}>
          {pending ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
      <p className="switch">
        New here? <Link to="/register" state={location.state}>Create an account</Link>
      </p>
    </AuthFrame>
  )
}

export function RegisterPage() {
  const { register, status } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [form, setForm] = useState({ displayName: '', email: '', password: '' })
  const [error, setError] = useState(null)
  const [pending, setPending] = useState(false)
  const to = location.state?.from || '/trees'

  if (status === 'signed-in') return <Navigate to={to} replace />

  const submit = async (e) => {
    e.preventDefault()
    setPending(true)
    setError(null)
    try {
      await register(form)
      navigate(to, { replace: true })
    } catch (err) {
      setError(err)
    } finally {
      setPending(false)
    }
  }

  const set = (k) => (e) => setForm({ ...form, [k]: e.target.value })
  return (
    <AuthFrame>
      <h1>Create an account</h1>
      <form className="form-grid" onSubmit={submit} noValidate>
        <FormError error={error} />
        <Field label="Your name" hint="Shown to relatives you invite." error={fieldError(error, 'displayName')}>
          {(p) => <input {...p} className="input" autoComplete="name" value={form.displayName} onChange={set('displayName')} />}
        </Field>
        <Field label="Email" error={fieldError(error, 'email')}>
          {(p) => <input {...p} className="input" type="email" autoComplete="email" value={form.email} onChange={set('email')} />}
        </Field>
        <Field label="Password" hint="At least 12 characters." error={fieldError(error, 'password')}>
          {(p) => <input {...p} className="input" type="password" autoComplete="new-password" value={form.password} onChange={set('password')} />}
        </Field>
        <button className="btn btn-primary" disabled={pending}>
          {pending ? 'Creating account…' : 'Create account'}
        </button>
      </form>
      <p className="switch">
        Already have an account? <Link to="/login" state={location.state}>Sign in</Link>
      </p>
    </AuthFrame>
  )
}
