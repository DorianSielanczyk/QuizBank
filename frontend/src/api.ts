export interface Category {
  id: number
  name: string
  questionCount: number
  readyCount: number
  flaggedCount: number
}

export interface AnswerOption {
  id: number
  text: string
  isCorrect: boolean
  explanation: string | null
  concern: string | null
  suggestedText: string | null
  confirmed: boolean
}

export type GenerationStatus = 'Pending' | 'Ready' | 'Failed'

export interface Question {
  id: number
  categoryId: number
  text: string
  correctAnswerText: string
  createdAt: string
  status: GenerationStatus
  generationError: string | null
  explanationText: string | null
  answerConcern: string | null
  suggestedAnswer: string | null
  answerConfirmed: boolean
  language: 'pl' | 'en'
  isMultiSelect: boolean
  options: AnswerOption[]
}

export interface QuizQuestion {
  id: number
  text: string
  explanationText: string | null
  answerConcern: string | null
  language: 'pl' | 'en'
  isMultiSelect: boolean
  options: AnswerOption[]
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(path, {
    headers: init?.body ? { 'Content-Type': 'application/json' } : undefined,
    ...init,
  })
  if (!response.ok) {
    let detail = `${response.status} ${response.statusText}`
    try {
      const problem = await response.json()
      if (problem.detail) detail = problem.detail
      else if (problem.errors) detail = Object.values(problem.errors).flat().join(' ')
      else if (problem.title) detail = problem.title
    } catch {
      // keep the status-based message
    }
    throw new Error(detail)
  }
  if (response.status === 204) return undefined as T
  return response.json()
}

export interface CategoryStats {
  categoryId: number
  name: string
  questionCount: number
  totalAttempts: number
  correctAttempts: number
  lastPracticedAt: string | null
}

export const api = {
  getCategories: () => request<Category[]>('/api/categories'),
  createCategory: (name: string) =>
    request<Category>('/api/categories', { method: 'POST', body: JSON.stringify({ name }) }),
  renameCategory: (id: number, name: string) =>
    request<Category>(`/api/categories/${id}`, { method: 'PUT', body: JSON.stringify({ name }) }),
  deleteCategory: (id: number) => request<void>(`/api/categories/${id}`, { method: 'DELETE' }),

  getQuestions: (categoryId: number) => request<Question[]>(`/api/categories/${categoryId}/questions`),
  getQuiz: (categoryId: number) => request<QuizQuestion[]>(`/api/categories/${categoryId}/quiz`),

  createQuestion: (categoryId: number, text: string, isMultiSelect: boolean, correctAnswers: string[]) =>
    request<Question>('/api/questions', {
      method: 'POST',
      body: JSON.stringify({ categoryId, text, isMultiSelect, correctAnswers }),
    }),
  updateQuestion: (
    id: number,
    categoryId: number,
    text: string,
    isMultiSelect: boolean,
    correctAnswers: string[],
  ) =>
    request<Question>(`/api/questions/${id}`, {
      method: 'PUT',
      body: JSON.stringify({ categoryId, text, isMultiSelect, correctAnswers }),
    }),
  deleteQuestion: (id: number) => request<void>(`/api/questions/${id}`, { method: 'DELETE' }),
  regenerateQuestion: (id: number) =>
    request<Question>(`/api/questions/${id}/regenerate`, { method: 'POST' }),
  acceptSuggestion: (id: number) =>
    request<Question>(`/api/questions/${id}/accept-suggestion`, { method: 'POST' }),
  confirmAnswer: (id: number) =>
    request<Question>(`/api/questions/${id}/confirm-answer`, { method: 'POST' }),
  acceptOptionSuggestion: (optionId: number) =>
    request<Question>(`/api/answer-options/${optionId}/accept-suggestion`, { method: 'POST' }),
  confirmOption: (optionId: number) =>
    request<Question>(`/api/answer-options/${optionId}/confirm`, { method: 'POST' }),
  removeAnswerOption: (optionId: number) =>
    request<Question>(`/api/answer-options/${optionId}`, { method: 'DELETE' }),

  updateAnswerOption: (id: number, text: string) =>
    request<Question>(`/api/answer-options/${id}`, {
      method: 'PUT',
      body: JSON.stringify({ text }),
    }),

  recordAttempt: (questionId: number, wasCorrect: boolean) =>
    request<void>('/api/attempts', {
      method: 'POST',
      body: JSON.stringify({ questionId, wasCorrect }),
    }),
  getStats: () => request<CategoryStats[]>('/api/stats'),
}

export function shuffle<T>(items: readonly T[]): T[] {
  const result = [...items]
  for (let i = result.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1))
    ;[result[i], result[j]] = [result[j], result[i]]
  }
  return result
}
