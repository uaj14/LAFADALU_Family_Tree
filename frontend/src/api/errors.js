export class ApiError extends Error {
  constructor(status, message, errors = null) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.errors = errors // { field: [messages] } for 400 validation errors
  }
}

// Message for a field from a validation error, or undefined.
export const fieldError = (err, field) => {
  if (!err?.errors) return undefined
  const key = Object.keys(err.errors).find((k) => k.toLowerCase() === field.toLowerCase())
  return key ? err.errors[key]?.[0] : undefined
}
