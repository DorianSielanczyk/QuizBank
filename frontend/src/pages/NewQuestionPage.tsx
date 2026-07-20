import { FormEvent, useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { api, Category } from '../api'
import CategoryCombobox from '../components/CategoryCombobox'

export default function NewQuestionPage() {
  const [searchParams] = useSearchParams()
  const [categories, setCategories] = useState<Category[]>([])
  const [categoryId, setCategoryId] = useState<number | null>(null)
  const [text, setText] = useState('')
  const [isMultiSelect, setIsMultiSelect] = useState(false)
  const [correctCount, setCorrectCount] = useState(2)
  const [correctAnswers, setCorrectAnswers] = useState<string[]>(['', '', '', ''])
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)

  useEffect(() => {
    api
      .getCategories()
      .then((loaded) => {
        setCategories(loaded)
        const preselected = Number(searchParams.get('categoryId'))
        if (preselected && loaded.some((c) => c.id === preselected)) {
          setCategoryId(preselected)
        }
      })
      .catch((e: Error) => setError(e.message))
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  const activeCount = isMultiSelect ? correctCount : 1
  const activeAnswers = correctAnswers.slice(0, activeCount).map((a) => a.trim())
  const answersValid = activeAnswers.every((a) => a.length > 0)

  function setAnswerAt(index: number, value: string) {
    setCorrectAnswers((current) => current.map((a, i) => (i === index ? value : a)))
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (categoryId === null || !text.trim() || !answersValid) return
    setSubmitting(true)
    setError(null)
    setSuccessMessage(null)
    try {
      const question = await api.createQuestion(categoryId, text.trim(), isMultiSelect, activeAnswers)
      setText('')
      setCorrectAnswers(['', '', '', ''])
      const categoryName = categories.find((c) => c.id === question.categoryId)?.name ?? 'category'
      setSuccessMessage(
        `Question added to "${categoryName}". Wrong-answer options are being generated in the background.`,
      )
    } catch (e) {
      setError((e as Error).message)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <section className="narrow">
      <h1>New question</h1>
      {error && <p className="error-banner">{error}</p>}
      {successMessage && (
        <p className="success-banner">
          {successMessage}{' '}
          {categoryId !== null && <Link to={`/categories/${categoryId}`}>View category</Link>}
        </p>
      )}

      {categories.length === 0 ? (
        <p className="muted">
          You need a category first — <Link to="/">create one here</Link>.
        </p>
      ) : (
        <form className="stacked-form" onSubmit={handleSubmit}>
          <label>
            Category
            <CategoryCombobox categories={categories} value={categoryId} onChange={setCategoryId} />
          </label>
          <label>
            Question text
            <textarea
              value={text}
              onChange={(e) => setText(e.target.value)}
              rows={5}
              placeholder="e.g. What does the SQL HAVING clause do?"
            />
          </label>
          <label className="checkbox-label">
            <input
              type="checkbox"
              checked={isMultiSelect}
              onChange={(e) => setIsMultiSelect(e.target.checked)}
            />
            Multiple choice (more than one correct answer)
          </label>
          {isMultiSelect && (
            <label>
              How many correct answers?
              <select
                value={correctCount}
                onChange={(e) => setCorrectCount(Number(e.target.value))}
              >
                {[1, 2, 3, 4].map((n) => (
                  <option key={n} value={n}>
                    {n}
                  </option>
                ))}
              </select>
            </label>
          )}
          {Array.from({ length: activeCount }, (_, i) => (
            <label key={i}>
              {activeCount === 1 ? 'Correct answer' : `Correct answer ${i + 1}`}
              <input
                value={correctAnswers[i]}
                onChange={(e) => setAnswerAt(i, e.target.value)}
                placeholder={
                  activeCount === 1 ? 'e.g. Filters groups produced by GROUP BY' : undefined
                }
              />
            </label>
          ))}
          {isMultiSelect && (
            <p className="muted">
              The question will have 4 options total: your {activeCount} correct answer(s) plus{' '}
              {4 - activeCount} AI-generated wrong answer(s).
            </p>
          )}
          <button
            type="submit"
            disabled={submitting || categoryId === null || !text.trim() || !answersValid}
          >
            {submitting ? 'Saving…' : 'Add question'}
          </button>
        </form>
      )}
    </section>
  )
}
