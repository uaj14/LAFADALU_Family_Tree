import { useId } from 'react'

// Label + control + hint + error, wired up for screen readers.
export default function Field({ label, hint, error, children }) {
  const id = useId()
  const hintId = hint ? `${id}-hint` : undefined
  const errId = error ? `${id}-err` : undefined
  const control = typeof children === 'function'
    ? children({ id, 'aria-describedby': [hintId, errId].filter(Boolean).join(' ') || undefined, 'aria-invalid': error ? true : undefined })
    : children
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {control}
      {hint && <span className="hint" id={hintId}>{hint}</span>}
      {error && <span className="error" id={errId}>{error}</span>}
    </div>
  )
}
