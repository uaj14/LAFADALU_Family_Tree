import { initials } from '../utils/format'

export default function Avatar({ person, size = 36 }) {
  if (person?.photoUrl) {
    return <img className="avatar avatar-photo" src={person.photoUrl} alt="" width={size} height={size} style={{ width: size, height: size }} />
  }
  return (
    <span className="avatar" style={{ width: size, height: size, fontSize: size * 0.38 }} aria-hidden="true">
      {initials(person)}
    </span>
  )
}
