import { useCallback, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, Category, Question } from '../api'

export default function CategoryPage() {
  const { id } = useParams()
  const categoryId = Number(id)
  const navigate = useNavigate()

  const [category, setCategory] = useState<Category | null>(null)
  const [questions, setQuestions] = useState<Question[] | null>(null)
  const [search, setSearch] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [editingId, setEditingId] = useState<number | null>(null)
  const [editText, setEditText] = useState('')
  const [editIsMulti, setEditIsMulti] = useState(false)
  const [editCount, setEditCount] = useState(1)
  const [editAnswers, setEditAnswers] = useState<string[]>(['', '', '', ''])
  const [editingOptionId, setEditingOptionId] = useState<number | null>(null)
  const [editOptionText, setEditOptionText] = useState('')

  const reload = useCallback(async () => {
    try {
      const [allCategories, loadedQuestions] = await Promise.all([
        api.getCategories(),
        api.getQuestions(categoryId),
      ])
      setCategory(allCategories.find((c) => c.id === categoryId) ?? null)
      setQuestions(loadedQuestions)
      setError(null)
    } catch (e) {
      setError((e as Error).message)
    }
  }, [categoryId])

  useEffect(() => {
    void reload()
  }, [reload])

  const hasPending = questions?.some((q) => q.status === 'Pending') ?? false
  useEffect(() => {
    if (!hasPending) return
    const timer = setInterval(() => void reload(), 2500)
    return () => clearInterval(timer)
  }, [hasPending, reload])

  async function handleDelete(question: Question) {
    if (!window.confirm('Delete this question?')) return
    try {
      await api.deleteQuestion(question.id)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  function beginEdit(question: Question) {
    const answers = question.options.filter((o) => o.isCorrect).map((o) => o.text)
    const filled = answers.length > 0 ? answers : [question.correctAnswerText]
    setEditingId(question.id)
    setEditText(question.text)
    setEditIsMulti(question.isMultiSelect)
    setEditCount(filled.length)
    setEditAnswers([...filled, '', '', ''].slice(0, 4))
  }

  async function handleSaveEdit(question: Question) {
    const count = editIsMulti ? editCount : 1
    const answers = editAnswers.slice(0, count).map((a) => a.trim())
    if (!editText.trim() || answers.some((a) => !a)) return
    try {
      await api.updateQuestion(question.id, question.categoryId, editText.trim(), editIsMulti, answers)
      setEditingId(null)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function handleSaveOption(optionId: number) {
    if (!editOptionText.trim()) return
    try {
      await api.updateAnswerOption(optionId, editOptionText.trim())
      setEditingOptionId(null)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function handleAcceptSuggestion(question: Question) {
    try {
      await api.acceptSuggestion(question.id)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function handleConfirmAnswer(question: Question) {
    try {
      await api.confirmAnswer(question.id)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function handleAcceptOptionSuggestion(optionId: number) {
    try {
      await api.acceptOptionSuggestion(optionId)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function handleConfirmOption(optionId: number) {
    try {
      await api.confirmOption(optionId)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function handleRemoveOption(question: Question, optionId: number) {
    const message =
      question.language === 'pl'
        ? 'Usunąć tę odpowiedź z pytania? Zwolnione miejsce wypełni nowa błędna odpowiedź AI.'
        : 'Remove this answer from the question? The freed slot will be filled with a new AI wrong answer.'
    if (!window.confirm(message)) return
    try {
      await api.removeAnswerOption(optionId)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function handleRegenerate(question: Question) {
    try {
      await api.regenerateQuestion(question.id)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  if (questions === null && !error) return <p>Loading…</p>

  const isFlagged = (q: Question) =>
    Boolean(q.answerConcern) || q.options.some((o) => o.isCorrect && o.concern)
  const readyCount = questions?.filter((q) => q.status === 'Ready' && !isFlagged(q)).length ?? 0

  return (
    <section>
      <p>
        <Link to="/">← All categories</Link>
      </p>
      <div className="page-heading">
        <h1>{category?.name ?? 'Category'}</h1>
        <div className="card-actions">
          <Link className="button-link secondary" to={`/new-question?categoryId=${categoryId}`}>
            Add question
          </Link>
          <button disabled={readyCount === 0} onClick={() => navigate(`/quiz/${categoryId}`)}>
            Start test {readyCount > 0 && `(${readyCount})`}
          </button>
        </div>
      </div>
      {error && <p className="error-banner">{error}</p>}

      {questions !== null && questions.length === 0 && (
        <p className="muted">No questions in this category yet.</p>
      )}

      {questions !== null && questions.length > 0 && (
        <input
          className="category-search"
          type="search"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          placeholder="Search questions…"
          aria-label="Search questions"
        />
      )}

      <ul className="card-list scrollable-list">
        {questions
          ?.filter((q) => q.text.toLowerCase().includes(search.trim().toLowerCase()))
          .map((question) => (
          <li key={question.id} className="card question-card">
            {editingId === question.id ? (
              <div className="stacked-form">
                <label>
                  Question text
                  <textarea
                    value={editText}
                    onChange={(e) => setEditText(e.target.value)}
                    rows={4}
                  />
                </label>
                <label className="checkbox-label">
                  <input
                    type="checkbox"
                    checked={editIsMulti}
                    onChange={(e) => setEditIsMulti(e.target.checked)}
                  />
                  Multiple choice (more than one correct answer)
                </label>
                {editIsMulti && (
                  <label>
                    How many correct answers?
                    <select value={editCount} onChange={(e) => setEditCount(Number(e.target.value))}>
                      {[1, 2, 3, 4].map((n) => (
                        <option key={n} value={n}>
                          {n}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
                {Array.from({ length: editIsMulti ? editCount : 1 }, (_, i) => (
                  <label key={i}>
                    {editIsMulti ? `Correct answer ${i + 1}` : 'Correct answer'}
                    <input
                      value={editAnswers[i]}
                      onChange={(e) =>
                        setEditAnswers((cur) => cur.map((a, j) => (j === i ? e.target.value : a)))
                      }
                    />
                  </label>
                ))}
                <p className="muted">
                  Changing the text or answers regenerates the wrong-answer options.
                </p>
                <div className="card-actions">
                  <button onClick={() => handleSaveEdit(question)}>Save</button>
                  <button className="secondary" onClick={() => setEditingId(null)}>
                    Cancel
                  </button>
                </div>
              </div>
            ) : (
              <>
                <div className="card-main">
                  <p className="question-text">{question.text}</p>
                  <p className="muted">
                    {question.isMultiSelect ? 'Correct answers: ' : 'Correct answer: '}
                    <strong>{question.correctAnswerText}</strong>
                    {question.isMultiSelect && (
                      <span className="badge badge-neutral concern-badge">multi-select</span>
                    )}
                    {isFlagged(question) && (
                      <span className="badge badge-review concern-badge">
                        {question.language === 'pl' ? '⚠️ potencjalny błąd' : '⚠️ potential error'}
                      </span>
                    )}
                  </p>
                  {isFlagged(question) && (
                    <p className="muted">
                      {question.language === 'pl'
                        ? 'To pytanie jest wyłączone z testów, dopóki nie rozwiążesz ostrzeżenia poniżej.'
                        : 'This question is excluded from tests until the warning below is resolved.'}
                    </p>
                  )}
                  {question.answerConcern && (
                    <>
                      <p className="concern-text">
                        {question.language === 'pl'
                          ? `AI ma wątpliwości co do zapisanej poprawnej odpowiedzi — AI sugeruje: ${question.answerConcern}`
                          : `The AI doubts the stored correct answer — AI suggests: ${question.answerConcern}`}
                      </p>
                      <div className="card-actions">
                        {question.suggestedAnswer && (
                          <button className="tiny" onClick={() => handleAcceptSuggestion(question)}>
                            {question.language === 'pl'
                              ? `Zaakceptuj odpowiedź AI („${question.suggestedAnswer}”)`
                              : `Accept AI answer ("${question.suggestedAnswer}")`}
                          </button>
                        )}
                        <button className="tiny secondary" onClick={() => handleConfirmAnswer(question)}>
                          {question.language === 'pl'
                            ? 'Moja odpowiedź jest poprawna'
                            : 'My answer is correct'}
                        </button>
                      </div>
                    </>
                  )}
                  {question.explanationText && (
                    <p className="muted explanation-preview">{question.explanationText}</p>
                  )}
                  {question.status === 'Pending' && (
                    <span className="status status-pending">Generating options…</span>
                  )}
                  {question.status === 'Failed' && (
                    <span className="status status-failed">
                      Generation failed{question.generationError && `: ${question.generationError}`}
                    </span>
                  )}
                  {question.status === 'Ready' && (
                    <ul className="option-preview">
                      {question.options.map((option) => (
                        <li key={option.id} className={option.isCorrect ? 'is-correct' : ''}>
                          {editingOptionId === option.id ? (
                            <span className="option-edit-form">
                              <input
                                value={editOptionText}
                                onChange={(e) => setEditOptionText(e.target.value)}
                                onKeyDown={(e) => {
                                  if (e.key === 'Enter') void handleSaveOption(option.id)
                                  if (e.key === 'Escape') setEditingOptionId(null)
                                }}
                                aria-label="Answer option text"
                                autoFocus
                              />
                              <button className="tiny" onClick={() => handleSaveOption(option.id)}>
                                Save
                              </button>
                              <button className="tiny secondary" onClick={() => setEditingOptionId(null)}>
                                Cancel
                              </button>
                            </span>
                          ) : (
                            <>
                              {option.text}
                              <button
                                className="option-edit-button"
                                title={
                                  option.isCorrect
                                    ? 'Edit this answer (also updates the stored correct answer)'
                                    : 'Edit this wrong answer manually'
                                }
                                onClick={() => {
                                  setEditingOptionId(option.id)
                                  setEditOptionText(option.text)
                                }}
                              >
                                ✏️
                              </button>
                              {option.isCorrect && option.concern && (
                                <span className="option-concern">
                                  <span className="concern-text">
                                    {question.language === 'pl'
                                      ? `⚠️ AI ma wątpliwości co do tej odpowiedzi — AI sugeruje: ${option.concern}`
                                      : `⚠️ The AI doubts this answer — AI suggests: ${option.concern}`}
                                  </span>
                                  <span className="card-actions">
                                    {option.suggestedText && (
                                      <button
                                        className="tiny"
                                        onClick={() => handleAcceptOptionSuggestion(option.id)}
                                      >
                                        {question.language === 'pl'
                                          ? `Zaakceptuj odpowiedź AI („${option.suggestedText}”)`
                                          : `Accept AI answer ("${option.suggestedText}")`}
                                      </button>
                                    )}
                                    <button
                                      className="tiny secondary"
                                      onClick={() => handleConfirmOption(option.id)}
                                    >
                                      {question.language === 'pl'
                                        ? 'Ta odpowiedź jest poprawna'
                                        : 'This answer is correct'}
                                    </button>
                                    {question.options.filter((o) => o.isCorrect).length > 1 && (
                                      <button
                                        className="tiny danger"
                                        onClick={() => handleRemoveOption(question, option.id)}
                                      >
                                        {question.language === 'pl'
                                          ? 'Usuń tę odpowiedź'
                                          : 'Remove this answer'}
                                      </button>
                                    )}
                                  </span>
                                </span>
                              )}
                            </>
                          )}
                        </li>
                      ))}
                    </ul>
                  )}
                </div>
                <div className="card-actions">
                  {question.status === 'Failed' && (
                    <button onClick={() => handleRegenerate(question)}>Retry generation</button>
                  )}
                  <button className="secondary" onClick={() => beginEdit(question)}>
                    Edit
                  </button>
                  <button className="danger" onClick={() => handleDelete(question)}>
                    Delete
                  </button>
                </div>
              </>
            )}
          </li>
        ))}
      </ul>
    </section>
  )
}
