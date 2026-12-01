import { test } from 'node:test'
import assert from 'node:assert/strict'
import config from '../vite.config.js'

function withEnv(values, run) {
  const before = Object.fromEntries(Object.keys(values).map((key) => [key, process.env[key]]))
  try {
    for (const [key, value] of Object.entries(values)) {
      if (value === undefined) delete process.env[key]
      else process.env[key] = value
    }
    return run()
  } finally {
    for (const [key, value] of Object.entries(before)) {
      if (value === undefined) delete process.env[key]
      else process.env[key] = value
    }
  }
}

test('only the dedicated local dist directory is automatically emptied', () => {
  for (const outDir of ['../Server/wwwroot', '.', '../assets', 'custom-build']) {
    withEnv({ VITE_OUT_DIR: outDir }, () => {
      assert.equal(config({ mode: 'test' }).build.emptyOutDir, false, outDir)
    })
  }
  withEnv({ VITE_OUT_DIR: 'dist' }, () => assert.equal(config({ mode: 'test' }).build.emptyOutDir, true))
})

test('deployment base supports subpaths and rejects invalid URL forms', () => {
  withEnv({ VITE_BASE: '/family/' }, () => assert.equal(config({ mode: 'test' }).base, '/family/'))
  for (const base of ['family/', '/family', '//elsewhere.test/']) {
    withEnv({ VITE_BASE: base }, () => assert.throws(() => config({ mode: 'test' }), /VITE_BASE/))
  }
})

test('frontend API proxy stays on the origin allowed by the development backend', () => {
  const { server } = config({ mode: 'test' })
  assert.equal(server.port, 5173)
  assert.equal(server.strictPort, true)
})
