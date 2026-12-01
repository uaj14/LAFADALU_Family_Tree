import { forwardRef, useEffect, useImperativeHandle, useRef } from 'react'
import * as d3 from 'd3'
import { NODE_H, NODE_W, ROW_H, MIN_SCALE, MAX_SCALE, clampScale, fitScale, viewportSize } from '../utils/familyLayout'
import { lifespan } from '../utils/format'
import './FamilyTreeChart.css'

export const PANEL_INSET = 384
const truncate = (s, n) => (s && s.length > n ? `${s.slice(0, n - 1)}…` : s || '')

function generationName(offset, perspectiveName, gen) {
  if (offset === null) return `Generation ${gen + 1}`
  const names = {
    '-4': 'Great-great-grandparents’ generation',
    '-3': 'Great-grandparents’ generation',
    '-2': 'Grandparents’ generation',
    '-1': 'Parents’ generation',
    0: `${perspectiveName}’s generation`,
    1: 'Children’s generation',
    2: 'Grandchildren’s generation',
    3: 'Great-grandchildren’s generation',
  }
  return names[offset] || `Generation ${gen + 1}`
}

/**
 * D3 family tree.
 * Data comes in already laid out (utils/familyLayout). D3 owns the SVG: data joins, zoom/pan,
 * and the highlight state. React owns everything around it.
 *
 * Imperative handle: zoomIn(), zoomOut(), fit(), centerOn(id)
 */
const FamilyTreeChart = forwardRef(function FamilyTreeChart(
  { layout, relations, perspectiveId, selectedId, highlightCategory, path, theme, onSelect },
  ref,
) {
  const svgRef = useRef(null)
  const zoomRef = useRef(null)
  const layoutRef = useRef(layout)
  layoutRef.current = layout
  const onSelectRef = useRef(onSelect)
  onSelectRef.current = onSelect
  const firstFit = useRef(false)
  const selectedRef = useRef(selectedId)
  selectedRef.current = selectedId

  // ---------- zoom behaviour (once) ----------
  useEffect(() => {
    const svg = d3.select(svgRef.current)
    const zoom = d3
      .zoom()
      .scaleExtent([MIN_SCALE, MAX_SCALE])
      .filter((event) => !event.button && (event.type !== 'dblclick'))
      .on('zoom', (event) => {
        svg.select('g.viewport').attr('transform', event.transform)
        // keep generation names pinned to the left edge of the screen
        const t = event.transform
        svg.selectAll('text.gen-label').attr('x', (-t.x) / t.k + 16 / t.k).attr('font-size', 12 / t.k)
      })
    svg.call(zoom).on('dblclick.zoom', null)
    zoomRef.current = zoom
    return () => {
      svg.interrupt()
      svg.on('.zoom', null)
    }
  }, [])

  // ---------- structure: bands, edges, nodes (whenever layout changes) ----------
  useEffect(() => {
    if (!layout) return
    const svg = d3.select(svgRef.current)
    const root = svg.select('g.viewport')
    const { minX, maxX } = layout.bounds
    const bandX = minX - 4000
    const bandW = maxX - minX + 8000

    // generation bands
    const gens = d3.range(layout.maxGen + 1)
    root
      .select('g.bands')
      .selectAll('g.band')
      .data(gens, (d) => d)
      .join((enter) => {
        const g = enter.append('g').attr('class', 'band')
        g.append('rect')
        g.append('text').attr('class', 'gen-label')
        return g
      })
      .call((g) =>
        g
          .select('rect')
          .attr('x', bandX)
          .attr('width', bandW)
          .attr('y', (d) => d * ROW_H - (ROW_H - NODE_H) / 2)
          .attr('height', ROW_H)
          .attr('class', (d) => (d % 2 ? 'band-odd' : 'band-even')),
      )
      .call((g) => g.select('text').attr('y', (d) => d * ROW_H - (ROW_H - NODE_H) / 2 + 20))

    // parent → child elbows
    root
      .select('g.edges')
      .selectAll('path.edge')
      .data(layout.childEdges, (d) => d.id)
      .join('path')
      .attr('class', (d) => `edge${d.adoptive ? ' adoptive' : ''}`)
      .attr('d', (d) => d.d)

    // marriages
    root
      .select('g.marriages')
      .selectAll('g.marriage')
      .data(layout.marriageEdges, (d) => d.id)
      .join((enter) => {
        const g = enter.append('g').attr('class', 'marriage')
        g.append('line')
        g.append('circle').attr('r', 4)
        return g
      })
      .call((g) => g.select('line').attr('x1', (d) => d.x1).attr('x2', (d) => d.x2).attr('y1', (d) => d.y1).attr('y2', (d) => d.y2))
      .call((g) => g.select('circle').attr('cx', (d) => (d.x1 + d.x2) / 2).attr('cy', (d) => (d.y1 + d.y2) / 2))

    // people
    root
      .select('g.nodes')
      .selectAll('g.node')
      .data(layout.nodes, (d) => d.id)
      .join((enter) => {
        const g = enter.append('g').attr('class', 'node').attr('tabindex', 0).attr('role', 'button')
        g.append('rect').attr('class', 'card').attr('width', NODE_W).attr('height', NODE_H)
        g.append('text').attr('class', 'name').attr('x', 14).attr('y', 24)
        g.append('text').attr('class', 'years').attr('x', 14).attr('y', 41)
        g.append('text').attr('class', 'rel').attr('x', 14).attr('y', 56)
        g.append('title')
        g.on('click', (event, d) => {
          event.stopPropagation()
          onSelectRef.current(d.id)
          centerOn(d.id, true, undefined, PANEL_INSET)
        })
        g.on('keydown', (event, d) => {
          if (event.key === 'Enter' || event.key === ' ') {
            event.preventDefault()
            event.stopPropagation()
            onSelectRef.current(d.id)
            centerOn(d.id, true, undefined, PANEL_INSET)
          }
        })
        g.on('focus', (_event, d) => {
          const t = d3.zoomTransform(svgRef.current)
          const inset = selectedRef.current != null ? PANEL_INSET : 0
          const { w, h } = size(inset)
          const x = t.applyX(d.x), y = t.applyY(d.y)
          if (x < 0 || y < 0 || x + NODE_W * t.k > w || y + NODE_H * t.k > h) centerOn(d.id, false, undefined, inset)
        })
        return g
      })
      .attr('transform', (d) => `translate(${d.x},${d.y})`)
      .classed('deceased', (d) => d.isLiving === false || d.deathYear != null)
      .classed('isolated', (d) => d.isolated)
      .call((g) => g.select('text.name').text((d) => truncate(`${d.firstName} ${d.lastName || ''}`.trim(), 21)))
      .call((g) => g.select('text.years').text((d) => lifespan(d) || ' '))

    svg.on('click', () => onSelectRef.current(null))
    const t0 = d3.zoomTransform(svgRef.current)
    svg.selectAll('text.gen-label').attr('x', (-t0.x) / t0.k + 16 / t0.k).attr('font-size', 12 / t0.k)

    if (!firstFit.current && layout.nodes.length) {
      firstFit.current = true
      const target = layout.byId.get(selectedId ?? perspectiveId)
      if (target) centerOn(target.id, false, 0.85, selectedId != null ? PANEL_INSET : 0)
      else fit(false)
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [layout])

  // ---------- state: perspective, selection, highlight, labels ----------
  useEffect(() => {
    if (!layout) return
    const svg = d3.select(svgRef.current)
    const pGen = perspectiveId != null ? layout.byId.get(perspectiveId)?.gen : null
    const pName = perspectiveId != null ? layout.byId.get(perspectiveId)?.firstName : ''
    svg.selectAll('text.gen-label').text((d) => generationName(pGen == null ? null : d - pGen, pName, d))

    const inCategory = (id) => {
      if (!highlightCategory) return true
      if (id === perspectiveId) return true
      return relations?.get(id)?.category === highlightCategory
    }
    const nodes = svg.selectAll('g.node')
    nodes
      .classed('is-perspective', (d) => d.id === perspectiveId)
      .classed('is-selected', (d) => d.id === selectedId)
      .classed('on-path', (d) => path.nodes.has(d.id))
      .classed('dim', (d) => !inCategory(d.id))
      .call((g) =>
        g.select('text.rel').text((d) => {
          if (d.id === perspectiveId) return 'Seen from here'
          const r = relations?.get(d.id)
          if (d.isolated && !r) return 'Not linked to anyone'
          return r ? truncate(r.label + (r.isAdoptive ? ' (adoptive)' : ''), 27) : ''
        }),
      )
      .attr('aria-label', (d) => {
        const r = relations?.get(d.id)
        return `${d.firstName} ${d.lastName || ''}${r ? `, ${r.label}` : ''}${d.id === perspectiveId ? ', starting point' : ''}`
      })
      .attr('aria-pressed', (d) => d.id === selectedId)
      .call((g) => g.select('title').text((d) => {
        const r = relations?.get(d.id)
        return `${d.firstName} ${d.lastName || ''}${r ? ` — ${r.label}` : ''}`
      }))

    const anyDim = Boolean(highlightCategory)
    svg.selectAll('path.edge')
      .classed('on-path', (d) => path.edges.has(d.id))
      .classed('dim', (d) => anyDim && !(inCategory(d.child) && d.parents.some(inCategory)))
    svg.selectAll('g.marriage')
      .classed('on-path', (d) => path.edges.has(d.id))
      .classed('dim', (d) => anyDim && !(inCategory(d.a) && inCategory(d.b)))

    // draw highlighted things on top
    svg.selectAll('path.edge.on-path').raise()
    svg.selectAll('g.node.is-selected, g.node.is-perspective').raise()
  }, [layout, relations, perspectiveId, selectedId, highlightCategory, path])

  // Keep the same world point in the centre when the chart viewport resizes.
  useEffect(() => {
    if (!svgRef.current || typeof ResizeObserver === 'undefined') return
    const inset = selectedId != null ? PANEL_INSET : 0
    let previous = size(inset)
    const observer = new ResizeObserver(() => {
      const next = size(inset)
      if (Math.abs(next.w - previous.w) + Math.abs(next.h - previous.h) < 1) return
      const svg = d3.select(svgRef.current)
      const t = d3.zoomTransform(svgRef.current)
      svg.interrupt().call(zoomRef.current.transform, d3.zoomIdentity.translate(t.x + (next.w - previous.w) / 2, t.y + (next.h - previous.h) / 2).scale(clampScale(t.k)))
      previous = next
    })
    observer.observe(svgRef.current)
    return () => observer.disconnect()
  }, [selectedId])

  // ---------- imperative controls ----------
  // `inset` = pixels on the right covered by the details panel, so things centre in the visible part
  // On phones the panel covers the bottom of the chart instead (see TreeViewPage.css)
  function size(inset = 0) {
    const r = svgRef.current.getBoundingClientRect()
    return viewportSize(r.width, r.height, inset, window.innerWidth <= 640)
  }
  const reduceMotion = () => window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  function zoomBy(factor) {
    const svg = d3.select(svgRef.current).interrupt()
    ;(reduceMotion() ? svg : svg.transition().duration(250)).call(zoomRef.current.scaleBy, factor)
  }
  function handleKeyDown(event) {
    if (event.altKey || event.ctrlKey || event.metaKey) return
    const directions = { ArrowLeft: [40, 0], ArrowRight: [-40, 0], ArrowUp: [0, 40], ArrowDown: [0, -40] }
    if (directions[event.key]) {
      event.preventDefault()
      const svg = d3.select(svgRef.current).interrupt()
      const k = d3.zoomTransform(svgRef.current).k
      const [x, y] = directions[event.key]
      svg.call(zoomRef.current.translateBy, x / k, y / k)
    } else if (['+', '=', '-', 'Home'].includes(event.key)) {
      event.preventDefault()
      if (event.key === 'Home') fit(true, selectedId != null ? PANEL_INSET : 0)
      else zoomBy(event.key === '-' ? 1 / 1.3 : 1.3)
    } else if (event.key === 'Escape') {
      event.preventDefault()
      onSelectRef.current(null)
    }
  }
  function centerOn(id, animate = true, scale, inset = 0) {
    const n = layoutRef.current?.byId.get(id)
    if (!n) return
    const svg = d3.select(svgRef.current)
    const { w, h } = size(inset)
    const k = clampScale(scale ?? Math.max(d3.zoomTransform(svgRef.current).k, 0.8))
    const t = d3.zoomIdentity.translate(w / 2 - (n.x + NODE_W / 2) * k, h / 2 - (n.y + NODE_H / 2) * k).scale(k)
    const reduce = reduceMotion()
    svg.interrupt()
    ;(animate && !reduce ? svg.transition().duration(550).ease(d3.easeCubicOut) : svg).call(zoomRef.current.transform, t)
  }
  function fit(animate = true, inset = 0) {
    const currentLayout = layoutRef.current
    if (!currentLayout) return
    const { minX, maxX, minY, maxY } = currentLayout.bounds
    const { w, h } = size(inset)
    const k = fitScale(currentLayout.bounds, w, h)
    const t = d3.zoomIdentity.translate(w / 2 - ((minX + maxX) / 2) * k, h / 2 - ((minY + maxY) / 2) * k).scale(k)
    const svg = d3.select(svgRef.current)
    const reduce = reduceMotion()
    svg.interrupt()
    ;(animate && !reduce ? svg.transition().duration(550) : svg).call(zoomRef.current.transform, t)
  }
  useImperativeHandle(ref, () => ({
    zoomIn: () => zoomBy(1.3),
    zoomOut: () => zoomBy(1 / 1.3),
    fit: (inset = 0) => fit(true, inset),
    centerOn: (id, inset = 0) => centerOn(id, true, undefined, inset),
  }))

  return (
    <div className="chart" data-theme={theme}>
      <svg ref={svgRef} className="chart-svg" role="group" tabIndex={0} onKeyDown={handleKeyDown} aria-label="Family tree. Arrow keys pan; plus and minus zoom; Home fits the tree. Tab through people and press Enter to select. Escape closes details.">
        <g className="viewport">
          <g className="bands" />
          <g className="edges" />
          <g className="marriages" />
          <g className="nodes" />
        </g>
      </svg>
    </div>
  )
})

export default FamilyTreeChart
