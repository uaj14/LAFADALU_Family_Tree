import { useState } from 'react'
import { initials } from '../utils/format'

export default function Avatar({ person, size = 36 }) {
  // Remember which URL failed so a broken or unreachable photo link (for example, offline) shows initials instead.
  const [failedUrl, setFailedUrl] = useState(null)
  const photoUrl = person?.photoUrl
  if (photoUrl && photoUrl !== failedUrl) {
    return (
      <img
        className="avatar avatar-photo"
        src={photoUrl}
        alt=""
        width={size}
        height={size}
        style={{ width: size, height: size }}
        onError={() => setFailedUrl(photoUrl)}
      />
    )
  }
  return (
    <span className="avatar" style={{ width: size, height: size, fontSize: size * 0.38 }} aria-hidden="true">
      {initials(person)}
    </span>
  )
}
