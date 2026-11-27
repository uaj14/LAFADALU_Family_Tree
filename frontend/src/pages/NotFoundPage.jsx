import { Link } from 'react-router-dom'
import { Empty } from '../components/States'

export default function NotFoundPage() {
  return (
    <main className="page">
      <Empty title="Page not found" action={<Link className="btn" to="/trees">Go to your trees</Link>}>
        The address may be mistyped, or the page was moved.
      </Empty>
    </main>
  )
}
