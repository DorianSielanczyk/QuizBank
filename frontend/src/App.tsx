import { useEffect, useState } from 'react'
import { NavLink, Route, Routes } from 'react-router-dom'
import CategoriesPage from './pages/CategoriesPage'
import CategoryPage from './pages/CategoryPage'
import NewQuestionPage from './pages/NewQuestionPage'
import QuizPage from './pages/QuizPage'
import StatsPage from './pages/StatsPage'

type Theme = 'dark' | 'light'

function initialTheme(): Theme {
  return localStorage.getItem('theme') === 'light' ? 'light' : 'dark'
}

export default function App() {
  const [theme, setTheme] = useState<Theme>(initialTheme)

  useEffect(() => {
    document.documentElement.dataset.theme = theme
    localStorage.setItem('theme', theme)
  }, [theme])

  return (
    <div className="app">
      <header className="app-header">
        <span className="app-title">QuizBank</span>
        <nav>
          <NavLink to="/" end>
            Categories
          </NavLink>
          <NavLink to="/new-question">New question</NavLink>
          <NavLink to="/stats">Statistics</NavLink>
        </nav>
        <button
          className="theme-toggle"
          onClick={() => setTheme(theme === 'dark' ? 'light' : 'dark')}
          title={theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
          aria-label={theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
        >
          {theme === 'dark' ? '☀️ Light' : '🌙 Dark'}
        </button>
      </header>
      <main className="app-main">
        <Routes>
          <Route path="/" element={<CategoriesPage />} />
          <Route path="/categories/:id" element={<CategoryPage />} />
          <Route path="/new-question" element={<NewQuestionPage />} />
          <Route path="/quiz/:id" element={<QuizPage />} />
          <Route path="/stats" element={<StatsPage />} />
        </Routes>
      </main>
    </div>
  )
}
