import { useState, useEffect, useCallback } from 'react'
import SearchBar from './components/SearchBar'
import SeriesForm from './components/SeriesForm'
import SeriesList from './components/SeriesList'
import { listSeries, createSeries, updateSeries, deleteSeries } from './api'

export default function App() {
  const [items, setItems] = useState([])
  const [query, setQuery] = useState('')
  const [editingItem, setEditingItem] = useState(null) // null = "add" mode
  const [error, setError] = useState(null)
  const [status, setStatus] = useState(null)

  // useCallback so this function has a stable identity across renders -
  // otherwise it would be a new function every render, which would make
  // the useEffect below re-run every render instead of only when query changes.
  const fetchItems = useCallback(() => {
    listSeries(query, status)
      .then(setItems)
      .catch((err) => setError(err.message))
  }, [query, status])

  // Re-fetch whenever the search query changes - including on first mount,
  // since query starts as ''.
  useEffect(() => {
    fetchItems()
  }, [fetchItems])

  async function handleSubmit(payload) {
    try {
      if (editingItem) {
        await updateSeries(editingItem.id, payload)
      } else {
        await createSeries(payload)
      }
      setEditingItem(null)
      fetchItems()
    } catch (err) {
      setError(err.message)
    }
  }

  async function handleDelete(id) {
    try {
      await deleteSeries(id)
      fetchItems()
    } catch (err) {
      setError(err.message)
    }
  }

  return (
    <div className="app">
      <h1>Series Tracker</h1>

      {error && <p className="error">{error}</p>}

      <SearchBar value={query} onChange={setQuery} status={status} onStatusChange={setStatus}/>

      <SeriesForm
        initialValue={editingItem}
        onSubmit={handleSubmit}
        onCancel={editingItem ? () => setEditingItem(null) : null}
      />

      <SeriesList items={items} onEdit={setEditingItem} onDelete={handleDelete} />
    </div>
  )
}
