import { describe, it, expect } from 'vitest'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import PageTreeView from './PageTreeView'
import type { PageNode } from '../api/types'

function leaf(pageId: string, url: string, dlr = 1): PageNode {
  return { pageId, url, domainLinkRatio: dlr, children: [] }
}

describe('PageTreeView', () => {
  it('renders the root node URL', () => {
    render(<PageTreeView root={leaf('1', 'http://example.com/start')} />)
    expect(screen.getByText('/start')).toBeInTheDocument()
  })

  it('colours the DLR badge by threshold (green ≥ 0.70, yellow ≥ 0.30, red < 0.30)', () => {
    const root: PageNode = {
      pageId: '1',
      url: 'http://example.com',
      domainLinkRatio: 0.9,
      children: [
        leaf('2', 'http://example.com/mid', 0.5),
        leaf('3', 'http://example.com/low', 0.1),
      ],
    }
    render(<PageTreeView root={root} />)

    expect(screen.getByText('0.90')).toHaveClass('text-green-600')
    expect(screen.getByText('0.50')).toHaveClass('text-yellow-600')
    expect(screen.getByText('0.10')).toHaveClass('text-red-500')
  })

  it('collapses nodes beyond depth 1 by default and expands them on click', async () => {
    // depth: root(0) -> child(1) -> grandchild(2) -> greatGrandchild(3)
    const root: PageNode = {
      pageId: '1',
      url: 'http://example.com',
      domainLinkRatio: 1,
      children: [{
        pageId: '2',
        url: 'http://example.com/child',
        domainLinkRatio: 1,
        children: [{
          pageId: '3',
          url: 'http://example.com/grandchild',
          domainLinkRatio: 1,
          children: [leaf('4', 'http://example.com/great')],
        }],
      }],
    }
    const user = userEvent.setup()
    render(<PageTreeView root={root} />)

    // The depth-2 grandchild node is open-by-default's boundary; its child (depth 3) is hidden.
    expect(screen.getByText('/grandchild')).toBeInTheDocument()
    expect(screen.queryByText('/great')).not.toBeInTheDocument()

    // Expand the grandchild node to reveal its child.
    const grandchildRow = screen.getByText('/grandchild').closest('li')!
    await user.click(within(grandchildRow).getAllByRole('button', { name: /expand/i })[0])

    expect(screen.getByText('/great')).toBeInTheDocument()
  })
})
