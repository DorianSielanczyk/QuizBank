import { FormEvent, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, Category } from '../api'

export default function CategoriesPage() {
  const [categories, setCategories] = useState<Category[] | null>(null)
  const [search, setSearch] = useState('')
  const [newName, setNewName] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [editingId, setEditingId] = useState<number | null>(null)
  const [editName, setEditName] = useState('')

  const reload = () =>
    api
      .getCategories()
      .then(setCategories)
      .catch((e: Error) => setError(e.message))

  useEffect(() => {
    void reload()
  }, [])

  async function handleCreate(event: FormEvent) {
    event.preventDefault()
    if (!newName.trim()) return
    setError(null)
    try {
      await api.createCategory(newName.trim())
      setNewName('')
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function handleRename(id: number) {
    if (!editName.trim()) return
    setError(null)
    try {
      await api.renameCategory(id, editName.trim())
      setEditingId(null)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function handleDelete(category: Category) {
    const suffix =
      category.questionCount > 0 ? ` and its ${category.questionCount} question(s)` : ''
    if (!window.confirm(`Delete category "${category.name}"${suffix}?`)) return
    setError(null)
    try {
      await api.deleteCategory(category.id)
      await reload()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  return (
    <section>
      <h1>Categories</h1>
      {error && <p className="error-banner">{error}</p>}

      <form className="inline-form" onSubmit={handleCreate}>
        <input
          value={newName}
          onChange={(e) => setNewName(e.target.value)}
          placeholder="New category name (e.g. SQL)"
          aria-label="New category name"
        />
        <button type="submit" disabled={!newName.trim()}>
          Add category
        </button>
      </form>

      {categories !== null && categories.length > 0 && (
        <input
          className="category-search"
          type="search"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          placeholder="Search categories…"
          aria-label="Search categories"
        />
      )}

      {categories === null ? (
        <p>Loading…</p>
      ) : categories.length === 0 ? (
        <p className="muted">No categories yet. Create your first one above.</p>
      ) : (
        <ul className="card-list scrollable-list">
          {categories
            .filter((c) => c.name.toLowerCase().includes(search.trim().toLowerCase()))
            .map((category) => (
            <li key={category.id} className="card">
              {editingId === category.id ? (
                <div className="inline-form">
                  <input
                    value={editName}
                    onChange={(e) => setEditName(e.target.value)}
                    aria-label="Category name"
                    autoFocus
                  />
                  <button onClick={() => handleRename(category.id)}>Save</button>
                  <button className="secondary" onClick={() => setEditingId(null)}>
                    Cancel
                  </button>
                </div>
              ) : (
                <>
                  <div className="card-main">
                    <Link className="card-title" to={`/categories/${category.id}`}>
                      {category.name}
                    </Link>
                    <span className="muted">
                      {category.questionCount} question(s)
                      {category.questionCount !== category.readyCount &&
                        ` · ${category.readyCount} ready`}
                      {category.flaggedCount > 0 && (
                        <span className="suggestion-note">
                          {' '}
                          ⚠️ {category.flaggedCount} suggestion(s) found!
                        </span>
                      )}
                    </span>
                  </div>
                  <div className="card-actions">
                    <Link className="button-link" to={`/quiz/${category.id}`}>
                      Start test
                    </Link>
                    <button
                      className="secondary"
                      onClick={() => {
                        setEditingId(category.id)
                        setEditName(category.name)
                      }}
                    >
                      Rename
                    </button>
                    <button className="danger" onClick={() => handleDelete(category)}>
                      Delete
                    </button>
                  </div>
                </>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
