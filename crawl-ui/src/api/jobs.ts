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

export function listJobs(page: number, size = 20): Promise<JobHistory> {
  return client.get<JobHistory>('/api/jobs', { params: { page, size } }).then(r => r.data)
}

export function cancelJob(jobId: string): Promise<void> {
  return client.delete(`/api/jobs/${jobId}`).then(() => undefined)
}
