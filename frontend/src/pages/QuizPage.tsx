import { useEffect, useMemo, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { AnswerOption, api, QuizQuestion, shuffle } from '../api'

type Phase = 'loading' | 'empty' | 'answering' | 'correct-reveal' | 'wrong-reveal' | 'finished'

export default function QuizPage() {
  const { id } = useParams()
  const categoryId = Number(id)

  const [questionsById, setQuestionsById] = useState<Map<number, QuizQuestion>>(new Map())
  const [queue, setQueue] = useState<number[]>([])
  const [mistakes, setMistakes] = useState<Map<number, number>>(new Map())
  const [phase, setPhase] = useState<Phase>('loading')
  const [selectedOptionId, setSelectedOptionId] = useState<number | null>(null)
  const [multiSelected, setMultiSelected] = useState<Set<number>>(new Set())
  const [presentationKey, setPresentationKey] = useState(0)
  const [error, setError] = useState<string | null>(null)

  const totalQuestions = questionsById.size
  const currentQuestion = queue.length > 0 ? questionsById.get(queue[0]) ?? null : null

  useEffect(() => {
    api
      .getQuiz(categoryId)
      .then((questions) => {
        if (questions.length === 0) {
          setPhase('empty')
          return
        }
        setQuestionsById(new Map(questions.map((q) => [q.id, q])))
        setQueue(shuffle(questions.map((q) => q.id)))
        setPhase('answering')
      })
      .catch((e: Error) => setError(e.message))
  }, [categoryId])

  const orderedOptions = useMemo(
    () => (currentQuestion ? shuffle(currentQuestion.options) : []),
    [currentQuestion, presentationKey],
  )

  function handleSelect(option: AnswerOption) {
    if (phase !== 'answering' || !currentQuestion) return

    if (currentQuestion.isMultiSelect) {
      setMultiSelected((current) => {
        const next = new Set(current)
        if (next.has(option.id)) next.delete(option.id)
        else next.add(option.id)
        return next
      })
      return
    }

    setSelectedOptionId(option.id)
    api.recordAttempt(currentQuestion.id, option.isCorrect).catch(() => undefined)

    if (option.isCorrect) {
      setPhase('correct-reveal')
    } else {
      setMistakes((current) => {
        const next = new Map(current)
        next.set(currentQuestion.id, (next.get(currentQuestion.id) ?? 0) + 1)
        return next
      })
      setPhase('wrong-reveal')
    }
  }

  function handleSubmitMulti() {
    if (phase !== 'answering' || !currentQuestion || multiSelected.size === 0) return

    const correctIds = new Set(
      currentQuestion.options.filter((o) => o.isCorrect).map((o) => o.id),
    )
    const isExactMatch =
      multiSelected.size === correctIds.size && [...multiSelected].every((id) => correctIds.has(id))

    api.recordAttempt(currentQuestion.id, isExactMatch).catch(() => undefined)

    if (isExactMatch) {
      setPhase('correct-reveal')
    } else {
      setMistakes((current) => {
        const next = new Map(current)
        next.set(currentQuestion.id, (next.get(currentQuestion.id) ?? 0) + 1)
        return next
      })
      setPhase('wrong-reveal')
    }
  }

  function handleContinue() {
    if (phase === 'correct-reveal') {
      const rest = queue.slice(1)
      setQueue(rest)
      setSelectedOptionId(null)
      setMultiSelected(new Set())
      setPresentationKey((k) => k + 1)
      setPhase(rest.length === 0 ? 'finished' : 'answering')
    } else if (phase === 'wrong-reveal') {
      setQueue((current) => {
        const [missed, ...rest] = current
        const insertAt = Math.floor(Math.random() * (rest.length + 1))
        rest.splice(insertAt, 0, missed)
        return rest
      })
      setSelectedOptionId(null)
      setMultiSelected(new Set())
      setPresentationKey((k) => k + 1)
      setPhase('answering')
    }
  }

  if (error) {
    return (
      <section className="narrow">
        <p className="error-banner">{error}</p>
        <Link to="/">← All categories</Link>
      </section>
    )
  }

  if (phase === 'loading') return <p>Loading…</p>

  if (phase === 'empty') {
    return (
      <section className="narrow">
        <h1>Nothing to test yet</h1>
        <p className="muted">
          This category has no testable questions. Questions may still be generating, or they are
          flagged with an AI warning ("potential error") and are excluded from tests until you
          resolve the warning in the category view.
        </p>
        <Link to={`/categories/${categoryId}`}>← Back to category</Link>
      </section>
    )
  }

  if (phase === 'finished') {
    const missedQuestions = [...mistakes.entries()]
      .map(([questionId, count]) => ({ question: questionsById.get(questionId)!, count }))
      .sort((a, b) => b.count - a.count)
    const totalMistakes = missedQuestions.reduce((sum, m) => sum + m.count, 0)

    return (
      <section className="narrow">
        <h1>Session complete 🎉</h1>
        <p>
          You mastered all <strong>{totalQuestions}</strong> question(s) with{' '}
          <strong>{totalMistakes}</strong> mistake(s).
        </p>
        {missedQuestions.length > 0 && (
          <>
            <h2>Questions you missed</h2>
            <ul className="card-list scrollable-list">
              {missedQuestions.map(({ question, count }) => (
                <li key={question.id} className="card">
                  <div className="card-main">
                    <p className="question-text">{question.text}</p>
                    <span className="muted">
                      {count} wrong attempt(s) · correct:{' '}
                      {question.options
                        .filter((o) => o.isCorrect)
                        .map((o) => o.text)
                        .join('; ')}
                    </span>
                  </div>
                </li>
              ))}
            </ul>
          </>
        )}
        <div className="card-actions summary-actions">
          <Link className="button-link" to={`/categories/${categoryId}`}>
            Back to category
          </Link>
          <button className="secondary" onClick={() => window.location.reload()}>
            Restart test
          </button>
        </div>
      </section>
    )
  }

  const masteredCount = totalQuestions - queue.length

  return (
    <section className="narrow quiz">
      <div className="quiz-progress">
        <span>
          Mastered {masteredCount} / {totalQuestions}
        </span>
        <span className="muted">{queue.length} remaining in queue</span>
      </div>

      <div className="quiz-question">
        <p className="question-text">{currentQuestion!.text}</p>
      </div>

      <div className="quiz-options">
        {orderedOptions.map((option, index) => {
          const isMulti = currentQuestion!.isMultiSelect
          let stateClass = ''
          if (isMulti) {
            if (phase === 'correct-reveal' || phase === 'wrong-reveal') {
              if (option.isCorrect && multiSelected.has(option.id)) stateClass = 'option-correct'
              else if (option.isCorrect) stateClass = 'option-missed'
              else if (multiSelected.has(option.id)) stateClass = 'option-wrong'
            } else if (multiSelected.has(option.id)) {
              stateClass = 'option-selected'
            }
          } else if (phase === 'correct-reveal' && option.id === selectedOptionId) {
            stateClass = 'option-correct'
          } else if (phase === 'wrong-reveal') {
            if (option.id === selectedOptionId) stateClass = 'option-wrong'
            else if (option.isCorrect) stateClass = 'option-correct'
          }
          return (
            <button
              key={option.id}
              className={`quiz-option${isMulti ? ' multi' : ''} ${stateClass}`}
              disabled={phase !== 'answering'}
              onClick={() => handleSelect(option)}
            >
              <span className="option-letter">{String.fromCharCode(65 + index)}</span>
              <span className="option-text">{option.text}</span>
            </button>
          )
        })}
      </div>

      {currentQuestion!.isMultiSelect && phase === 'answering' && (
        <div className="quiz-continue">
          <p className="muted">Select all answers you think are correct, then submit.</p>
          <button disabled={multiSelected.size === 0} onClick={handleSubmitMulti}>
            Submit answer
          </button>
        </div>
      )}

      {(phase === 'correct-reveal' || phase === 'wrong-reveal') && (
        <div className="quiz-continue">
          {currentQuestion!.isMultiSelect ? (
            <div className="explanation multi-explanations">
              {currentQuestion!.options
                .filter((o) => o.isCorrect)
                .map((o) => (
                  <p key={o.id}>
                    <strong>{o.text}</strong>
                    {o.explanation ? ` — ${o.explanation}` : ''}
                  </p>
                ))}
            </div>
          ) : (
            currentQuestion!.explanationText && (
              <p className="explanation">{currentQuestion!.explanationText}</p>
            )
          )}
          {currentQuestion!.answerConcern && (
            <p className="concern-text">
              {currentQuestion!.language === 'pl'
                ? `⚠️ AI ma wątpliwości co do zapisanej poprawnej odpowiedzi — AI sugeruje: ${currentQuestion!.answerConcern}`
                : `⚠️ The AI doubts the stored correct answer — AI suggests: ${currentQuestion!.answerConcern}`}
            </p>
          )}
          <button autoFocus onClick={handleContinue}>
            Continue
          </button>
        </div>
      )}
    </section>
  )
}
