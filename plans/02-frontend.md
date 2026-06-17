# Frontend Plan

## Stack
| Concern | Choice |
|---|---|
| Framework | React 18 + TypeScript + Vite |
| Routing | React Router v6 |
| Data fetching / polling | TanStack Query (React Query v5) |
| HTTP client | Axios |
| Styling | Tailwind CSS v3 |
| Base URL config | `.env` → `VITE_API_BASE_URL=http://localhost:5000` |

---

## Phase 1 — Project Skeleton

**Goal:** App boots, router works, API base URL wired.

- `npm create vite@latest crawl-ui -- --template react-ts`
- Install: `react-router-dom`, `@tanstack/react-query`, `axios`, `tailwindcss`
- Layout shell: top nav with links to **New Crawl** and **History**
- `src/api/client.ts` — Axios instance reading `VITE_API_BASE_URL` from `import.meta.env`
- Global `QueryClientProvider` + `ReactQueryDevtools` (dev only)
- Verify: `npm run dev` opens blank shell with nav

---

## Phase 2 — TypeScript API Contract

**Goal:** Typed DTOs matching backend responses; zero `any`.

```ts
// src/api/types.ts
type JobStatus = 'Pending' | 'Running' | 'Completed' | 'Failed' | 'Canceled'

interface JobSummary {
  jobId: string
  url: string
  status: JobStatus
  createdAt: string
  startedAt: string | null
  completedAt: string | null
  failureReason: string | null
  pagesCrawled: number
}

interface PageNode {
  pageId: string
  url: string
  domainLinkRatio: number
  children: PageNode[]
}

interface JobTree {
  jobId: string
  root: PageNode
}

interface JobHistory {
  items: JobSummary[]
  totalCount: number
  page: number
  size: number
}
```

`src/api/jobs.ts` — one function per endpoint (`createJob`, `getJob`, `getJobTree`, `listJobs`, `cancelJob`).

---

## Phase 3 — New Crawl Page (`/`)

**Goal:** User submits URL, is redirected to Job Details.

- URL `<input>` + optional Max Depth selector (1–5, default 2)
- Client-side validation: non-empty, valid `http(s)://` URL
- On submit: `POST /api/jobs` → navigate to `/jobs/:jobId`
- Disable button + show spinner while pending
- Show inline error on API failure

---

## Phase 4 — Job Details Page (`/jobs/:jobId`)

**Goal:** Live status while running; tree view when complete.

- `useQuery` with `refetchInterval: 2000` while status is `Pending` or `Running`; stop polling once terminal
- Header shows: URL, status badge (color-coded), timestamps
- **Running state:** indeterminate progress bar + "Pages crawled: N" counter
- **Completed state:** fetch tree (`GET /api/jobs/{jobId}/tree`) and render `<TreeView>`
- **Failed state:** show `failureReason` alert box
- **Canceled state:** neutral banner
- Cancel button (calls `DELETE /api/jobs/{jobId}`) visible only when `Pending` or `Running`

---

## Phase 5 — Tree View Component

**Goal:** Recursive collapsible tree with DLR per node.

- `<TreeNode>` renders URL (truncated with tooltip), Domain Link Ratio badge
- Nodes collapsed by default beyond depth 1; click to expand/collapse
- DLR displayed as percentage (e.g., `72%`) with color: green ≥ 0.7, yellow 0.3–0.7, red < 0.3
- Handles empty root gracefully ("No pages crawled")

---

## Phase 6 — History Page (`/history`)

**Goal:** Paginated table of past jobs.

- `GET /api/jobs?page=N&size=20` fetched via React Query
- Table columns: URL, Status, Created At, Completed At
- Rows are clickable → navigate to `/jobs/:jobId`
- Pagination controls (prev / next / page numbers)
- Empty state message when no jobs exist

---

## Phase 7 — Polish & Error Handling

**Goal:** No unhandled errors visible to user.

- Global React Query `onError` handler → toast/alert with message
- Loading skeleton placeholders (gray animated bars) for all async data
- 404 route → friendly "Page not found" view
- `ErrorBoundary` wrapper on page components
