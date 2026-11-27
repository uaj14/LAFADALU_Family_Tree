export default function Logo({ size = 22 }) {
  return (
    <svg width={size} height={size} viewBox="0 0 32 32" aria-hidden="true">
      <g fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round">
        <path d="M16 9v6M8 15h16M8 15v5M24 15v5M16 15v5" />
      </g>
      <circle cx="16" cy="7.5" r="3" fill="#fff" />
      <circle cx="8" cy="23" r="3" fill="#fff" />
      <circle cx="16" cy="23" r="3" fill="#fff" />
      <circle cx="24" cy="23" r="3" fill="#fff" />
    </svg>
  )
}
