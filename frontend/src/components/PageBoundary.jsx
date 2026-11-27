import { Component } from 'react'
import { Link, useLocation } from 'react-router-dom'

class Boundary extends Component {
  state = { failed: false }
  static getDerivedStateFromError() { return { failed: true } }
  componentDidCatch(error) { console.error('Unable to render this page:', error) }
  render() {
    if (!this.state.failed) return this.props.children
    return (
      <main className="state" role="alert">
        <h1>This page could not load</h1>
        <p>Try reloading the page. If the problem continues, return to your trees.</p>
        <div className="form-actions">
          <button className="btn btn-primary" onClick={() => window.location.reload()}>Reload page</button>
          <Link className="btn" to="/trees">Your trees</Link>
        </div>
      </main>
    )
  }
}

export default function PageBoundary({ children }) {
  const location = useLocation()
  return <Boundary key={location.pathname}>{children}</Boundary>
}
