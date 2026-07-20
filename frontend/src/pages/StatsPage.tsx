import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, CategoryStats } from '../api'

const NEEDS_REVIEW_BELOW = 70

function accuracyOf(stats: CategoryStats): number | null {
  if (stats.totalAttempts === 0) return null
  return Math.round((stats.correctAttempts / stats.totalAttempts) * 100)
}

function formatDate(iso: string | null): string {
  if (!iso) return 'never'
  return new Date(iso).toLocaleString(undefined, {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })
}

export default function StatsPage() {
  const [stats, setStats] = useState<CategoryStats[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    api
      .getStats()
      .then(setStats)
      .catch((e: Error) => setError(e.message))
  }, [])

  if (error) return <p className="error-banner">{error}</p>
  if (stats === null) return <p>Loading…</p>

  const sorted = [...stats].sort((a, b) => {
    const accA = accuracyOf(a)
    const accB = accuracyOf(b)
    if (accA === null && accB === null) return a.name.localeCompare(b.name)
    if (accA === null) return -1
    if (accB === null) return 1
    return accA - accB
  })

  return (
    <section>
      <h1>Statistics</h1>
      <p className="muted">
        Accuracy is based on every answer you have given in test sessions. Categories that most
        need repetition are listed first.
      </p>

      {sorted.length === 0 ? (
        <p className="muted">
          No categories yet — <Link to="/">create one</Link> to get started.
        </p>
      ) : (
        <ul className="card-list scrollable-list">
          {sorted.map((s) => {
            const accuracy = accuracyOf(s)
            const needsReview = accuracy !== null && accuracy < NEEDS_REVIEW_BELOW
            return (
              <li key={s.categoryId} className="card stats-card">
                <div className="card-main">
                  <div className="stats-title-row">
                    <Link className="card-title" to={`/categories/${s.categoryId}`}>
                      {s.name}
                    </Link>
                    {accuracy === null ? (
                      <span className="badge badge-neutral">⚪ Not practiced yet</span>
                    ) : needsReview ? (
                      <span className="badge badge-review">⚠️ Needs repetition</span>
                    ) : (
                      <span className="badge badge-good">✓ Going well</span>
                    )}
                  </div>
                  <div className="accuracy-row">
                    <div
                      className="accuracy-meter"
                      role="meter"
                      aria-valuemin={0}
                      aria-valuemax={100}
                      aria-valuenow={accuracy ?? 0}
                      aria-label={`${s.name} accuracy`}
                    >
                      <div
                        className="accuracy-fill"
                        style={{ width: `${accuracy ?? 0}%` }}
                      />
                    </div>
                    <span className="accuracy-value">
                      {accuracy === null ? '—' : `${accuracy}%`}
                    </span>
                  </div>
                  <span className="muted">
                    {s.questionCount} question(s) · {s.correctAttempts}/{s.totalAttempts} answers
                    correct · last practiced: {formatDate(s.lastPracticedAt)}
                  </span>
                </div>
                <div className="card-actions">
                  <Link className="button-link" to={`/quiz/${s.categoryId}`}>
                    Start test
                  </Link>
                </div>
              </li>
            )
          })}
        </ul>
      )}
    </section>
  )
}
