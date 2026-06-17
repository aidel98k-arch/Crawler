import client from './client'
import type {
  CreateJobRequest,
  CreateJobResponse,
  JobHistory,
  JobSummary,
  JobTree,
} from './types'

export function createJob(body: CreateJobRequest): Promise<CreateJobResponse> {
  return client.post<CreateJobResponse>('/api/jobs', body).then(r => r.data)
}

export function getJob(jobId: string): Promise<JobSummary> {
  return client.get<JobSummary>(`/api/jobs/${jobId}`).then(r => r.data)
}

export function getJobTree(jobId: string): Promise<JobTree> {
  return client.get<JobTree>(`/api/jobs/${jobId}/tree`).then(r => r.data)
}

export function listJobs(page: number, size = 20, status?: string): Promise<JobHistory> {
  const params: Record<string, string | number> = { page, size }
  if (status) params.status = status
  return client.get<JobHistory>('/api/jobs', { params }).then(r => r.data)
}

export function cancelJob(jobId: string): Promise<void> {
  return client.delete(`/api/jobs/${jobId}`).then(() => undefined)
}
