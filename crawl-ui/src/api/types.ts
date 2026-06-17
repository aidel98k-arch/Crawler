export type JobStatus = 'Pending' | 'Running' | 'Completed' | 'Failed' | 'Canceled'

export interface JobSummary {
  jobId: string
  url: string
  status: JobStatus
  createdAt: string
  startedAt: string | null
  completedAt: string | null
  failureReason: string | null
  pagesCrawled: number
}

export interface PageNode {
  pageId: string
  url: string
  domainLinkRatio: number
  children: PageNode[]
}

export interface JobTree {
  jobId: string
  root: PageNode
}

export interface JobHistory {
  items: JobSummary[]
  totalCount: number
  page: number
  size: number
}

export interface CreateJobRequest {
  url: string
  maxDepth?: number
}

export interface CreateJobResponse {
  jobId: string
}
