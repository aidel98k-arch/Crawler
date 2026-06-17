import { useState } from 'react'
import type { PageNode } from '../api/types'

function dlrColor(ratio: number): string {
  if (ratio >= 0.7) return 'text-green-600'
  if (ratio >= 0.3) return 'text-yellow-600'
  return 'text-red-500'
}

function dlrBg(ratio: number): string {
  if (ratio >= 0.7) return 'bg-green-100'
  if (ratio >= 0.3) return 'bg-yellow-100'
  return 'bg-red-100'
}

interface NodeProps {
  node: PageNode
  depth: number
}

function TreeNode({ node, depth }: NodeProps) {
  const [open, setOpen] = useState(depth < 2)
  const hasChildren = node.children.length > 0

  const host = (() => {
    try { return new URL(node.url).hostname } catch { return node.url }
  })()

  const path = (() => {
    try {
      const u = new URL(node.url)
      return u.pathname + u.search || '/'
    } catch { return '' }
  })()

  return (
    <li>
      <div
        className="flex items-start gap-1.5 py-1 px-1 rounded hover:bg-gray-50 group"
        style={{ paddingLeft: `${depth * 20 + 4}px` }}
      >
        {/* Expand/collapse toggle */}
        <button
          onClick={() => setOpen(o => !o)}
          className={`mt-0.5 flex-shrink-0 w-4 h-4 flex items-center justify-center text-gray-400 hover:text-gray-700 transition-transform ${hasChildren ? '' : 'invisible'}`}
          aria-label={open ? 'Collapse' : 'Expand'}
        >
          <svg
            viewBox="0 0 10 10"
            className={`w-2.5 h-2.5 transition-transform ${open ? 'rotate-90' : ''}`}
            fill="currentColor"
          >
            <path d="M3 1l4 4-4 4V1z" />
          </svg>
        </button>

        {/* URL */}
        <div className="flex-1 min-w-0">
          <a
            href={node.url}
            target="_blank"
            rel="noopener noreferrer"
            className="text-sm text-blue-600 hover:underline break-all"
            title={node.url}
          >
            <span className="text-gray-400 text-xs">{host}</span>
            <span className="font-medium">{path}</span>
          </a>
        </div>

        {/* DLR badge */}
        <span
          className={`flex-shrink-0 text-xs font-mono px-1.5 py-0.5 rounded ${dlrBg(node.domainLinkRatio)} ${dlrColor(node.domainLinkRatio)}`}
          title="Domain Link Ratio"
        >
          {node.domainLinkRatio.toFixed(2)}
        </span>

        {/* Children count when collapsed */}
        {hasChildren && !open && (
          <span className="flex-shrink-0 text-xs text-gray-400 mt-0.5">
            {node.children.length}↓
          </span>
        )}
      </div>

      {hasChildren && open && (
        <ul>
          {node.children.map(child => (
            <TreeNode key={child.pageId} node={child} depth={depth + 1} />
          ))}
        </ul>
      )}
    </li>
  )
}

interface Props {
  root: PageNode
}

export default function PageTreeView({ root }: Props) {
  return (
    <div className="rounded-md border border-gray-200 bg-white overflow-auto max-h-[60vh]">
      {/* Legend */}
      <div className="flex items-center gap-4 px-3 py-2 border-b border-gray-100 bg-gray-50 text-xs text-gray-500">
        <span className="font-medium">DLR</span>
        <span className="flex items-center gap-1"><span className="w-2 h-2 rounded-full bg-green-400 inline-block" />≥ 0.70</span>
        <span className="flex items-center gap-1"><span className="w-2 h-2 rounded-full bg-yellow-400 inline-block" />0.30–0.69</span>
        <span className="flex items-center gap-1"><span className="w-2 h-2 rounded-full bg-red-400 inline-block" />&lt; 0.30</span>
        <span className="ml-auto text-gray-400">Click URL to open · click ▶ to expand</span>
      </div>
      <ul className="py-1">
        <TreeNode node={root} depth={0} />
      </ul>
    </div>
  )
}
