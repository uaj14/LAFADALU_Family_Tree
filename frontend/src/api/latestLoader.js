// One request may update a resource at a time: older completions are ignored.
export function createLatestLoader() {
  let revision = 0
  return {
    run(load, { onStart, onSuccess, onError }) {
      const current = ++revision
      onStart()
      return Promise.resolve().then(load).then(
        (data) => {
          if (current === revision) onSuccess(data)
          return data
        },
        (error) => {
          if (current === revision) onError(error)
          return undefined
        },
      )
    },
    invalidate() { revision += 1 },
  }
}
